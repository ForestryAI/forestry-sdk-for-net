using System.ClientModel;
using System.ClientModel.Primitives;
using System.IO.Pipelines;
using Forestry.Core;
using Forestry.Serialization;
using Forestry.Serialization.Observing;

namespace Forestry.ADX
{
    /// <summary>
    /// Uploads the telemetries of documents to Azure Blob Storage, laid out for Azure Data Explorer (ADX) to read as
    /// external tables. Talks to Blob Storage only, never to ADX
    /// </summary>
    /// <remarks>
    /// Thread-safe: one client uploads any number of documents, also at the same time.
    /// </remarks>
    public class AzureDataExplorerClient
    {
        private const string StorageScope = "https://storage.azure.com/.default";
        private const string StorageVersion = "2025-01-05";

        private readonly TelemetryBlockOperations _operations;
        private readonly ManifestOperations _manifests;

        /// <summary>
        /// For mocking
        /// </summary>
        protected AzureDataExplorerClient()
        {
            Container = null!;
            Options = new AzureDataExplorerClientOptions();
            _operations = null!;
            _manifests = null!;
        }

        /// <summary>
        /// Creates a client uploading to a container, which must exist
        /// </summary>
        /// <param name="container">The container's URL, e.g. <c>https://account.blob.core.windows.net/telemetries</c></param>
        /// <param name="credential">
        /// The identity, e.g. Azure.Identity's <c>DefaultAzureCredential</c>. It needs a role that can write blobs, such as
        /// Storage Blob Data Contributor
        /// </param>
        /// <param name="options">The client's options; never changed</param>
        /// <exception cref="ArgumentNullException"><paramref name="container"/> or <paramref name="credential"/> is null</exception>
        public AzureDataExplorerClient(Uri container, AuthenticationTokenProvider credential, AzureDataExplorerClientOptions? options = null)
        {
            ArgumentNullException.ThrowIfNull(container);
            ArgumentNullException.ThrowIfNull(credential);

            Container = container;
            Options = options ?? new AzureDataExplorerClientOptions();

            ClientPipeline pipeline = ForestryClientPipeline.Create(
                Options,
                typeof(AzureDataExplorerClient).Assembly,
                applicationId: null,
                perCallPolicies: [new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-version", StorageVersion))],
                perTryPolicies:
                [
                    new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-date", DateTimeOffset.UtcNow.ToString("r"))),
                    new ForestryBearerTokenPolicy(credential, StorageScope, Options.TimeProvider)
                ],
                beforeTransportPolicies: []);
            _operations = new TelemetryBlockOperations(pipeline, container);
            _manifests = new ManifestOperations(pipeline, container);
        }

        /// <summary>
        /// The manifests' Blob Storage calls, through the client's pipeline (ADX spec 003, research R6)
        /// </summary>
        internal ManifestOperations Manifests => _manifests;

        /// <summary>
        /// The line per manifest name the client's uploads wait in (ADX spec 004, research R1)
        /// </summary>
        internal ManifestQueue Queue { get; } = new();

        /// <summary>
        /// The container uploaded to
        /// </summary>
        public Uri Container { get; }

        /// <summary>
        /// The client's options
        /// </summary>
        public AzureDataExplorerClientOptions Options { get; }

        /// <summary>
        /// Uploads one document. Its telemetries are sent while it is read, and become visible only once all of it was read
        /// </summary>
        /// <param name="document">The document; left open</param>
        /// <param name="options">How this kind of document is read and where its telemetries go</param>
        /// <param name="cancellationToken">Cancels reading and sending; once the document is read, its commits run to their end</param>
        /// <returns>What was done with each blob. A refused commit is reported here and does not throw</returns>
        /// <exception cref="ClientResultException">A block was refused; nothing was committed</exception>
        /// <exception cref="OperationCanceledException">Cancelled; nothing was committed</exception>
        public virtual Task<ClientResult<UploadResult>> UploadAsync(
            Stream document, UploadOptions options, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(options);

            return UploadAsync(deserialize => TelemetrySerialization.DeserializeAsync(document, deserialize, cancellationToken), options, cancellationToken);
        }

        /// <inheritdoc cref="UploadAsync(Stream, UploadOptions, CancellationToken)"/>
        public virtual Task<ClientResult<UploadResult>> UploadAsync(
            PipeReader document, UploadOptions options, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(options);

            return UploadAsync(deserialize => TelemetrySerialization.DeserializeAsync(document, deserialize, cancellationToken), options, cancellationToken);
        }

        private async Task<ClientResult<UploadResult>> UploadAsync(
            Func<DeserializeOptions, IAsyncEnumerable<Telemetry>> deserialize, UploadOptions options, CancellationToken cancellationToken)
        {
            if (options.BlockSize > options.TargetSize)
            {
                throw new ArgumentException(
                    $"{nameof(UploadOptions.BlockSize)} ({options.BlockSize}) is above {nameof(UploadOptions.TargetSize)} ({options.TargetSize}).", nameof(options));
            }

            UploadClock clock = new(Options.TimeProvider);
            TelemetryObserver observer = new(_operations, options, clock);
            ManifestLeases? leases = null;
            IdentityObserver? identity = null;

            // with an identification, the identity observer stands in front, leaving out what was stored before (spec 003, R1)
            if (options.CreateIdentification is { } createIdentification)
            {
                TelemetryIdentification identification = createIdentification()
                    ?? throw new InvalidOperationException($"{nameof(UploadOptions)}.{nameof(UploadOptions.CreateIdentification)} returned null.");
                leases = new ManifestLeases(_manifests, Queue, options, identification.Name, Options.TimeProvider, Options.Random, clock);
                identity = new IdentityObserver(observer, identification, leases, options);
            }

            UploadResult result;
            PipelineResponse? response;

            try
            {
                ObservedDeserialization deserialization = options.Rent();
                deserialization.Observer = (IAsyncObserver<Telemetry>?)identity ?? observer;

                await foreach (Telemetry _ in deserialize(deserialization.Options).ConfigureAwait(false))
                {
                    // TODO: controls affecting the reading go here, e.g. pacing; retries with backoff and jitter are the pipeline's.
                    // The observer already has the telemetry. Stop by throwing, not with break: what follows the loop commits
                }

                options.Return(deserialization);

                cancellationToken.ThrowIfCancellationRequested();

                if (leases is not null)
                {
                    // a lease lost now fails the upload with nothing committed (R6)
                    await leases.RenewBeforeCommitsAsync().ConfigureAwait(false);
                }

                long committing = clock.Start();
                (result, response) = await observer.CommitAsync().ConfigureAwait(false);
                clock.Add(UploadPhase.MetricCommit, committing);

                if (identity is not null)
                {
                    // saved only when every commit succeeded; otherwise released unsaved: duplicates, never a loss (R7)
                    if (result.Blobs.All(blob => blob.ResponseType != UploadResponseType.NotCommitted))
                    {
                        await leases!.SaveAsync().ConfigureAwait(false);
                    }

                    result = new UploadResult(result.Blobs, result.Ignored, identity.Copies, identity.Manifests);
                }
            }
            finally
            {
                if (leases is not null)
                {
                    await leases.ReleaseAsync().ConfigureAwait(false);
                }
            }

            // after the release, so every phase is in (ADX spec 004, R5)
            result.Timings = clock.Stop();
            return ClientResult.FromValue(result, response ?? new EmptyPipelineResponse());
        }
    }
}
