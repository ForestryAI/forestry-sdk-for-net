using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;

namespace Forestry.ADX
{
    /// <summary>
    /// The Blob Storage calls of manifests, through the client's pipeline as the block calls are (ADX spec 003, research
    /// R6): Put Blob to create a manifest or save it under its lease, Get Blob to read it, and Lease Blob
    /// </summary>
    /// <remarks>
    /// Messages name the manifest and the call, never the request's URL or headers: the container's URL may carry a
    /// signature (constitution S0). A lease id is not a credential: it only proves who holds the lease.
    /// </remarks>
    internal sealed class ManifestOperations(ClientPipeline pipeline, Uri container)
    {
        /// <summary>
        /// How long a lease lasts: Blob Storage's shortest, so a crashed holder blocks other uploads no longer than this
        /// (research R6)
        /// </summary>
        public static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(15);

        private const string ContentType = "application/json";

        private readonly string _container = container.GetLeftPart(UriPartial.Path).TrimEnd('/');

        /// <summary>
        /// Creates a manifest unless one of that name exists
        /// </summary>
        /// <param name="name">The manifest's name within the container</param>
        /// <param name="content">An empty manifest of its scope</param>
        /// <param name="cancellationToken"></param>
        /// <returns>Whether it was created; false when it existed already: <c>409 BlobAlreadyExists</c>, or
        /// <c>412 LeaseIdMissing</c> when another holds its lease, since Blob Storage checks the lease first (ADX spec 004,
        /// found on a real account at T043)</returns>
        /// <exception cref="ClientResultException">The call was refused otherwise, after its retries</exception>
        public async Task<bool> CreateAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            using PipelineMessage message = CreateMessage(name, null, "PUT");
            message.Request.Content = BinaryContent.Create(new BinaryData(content));
            message.Request.Headers.Set("x-ms-blob-type", "BlockBlob");
            message.Request.Headers.Set("x-ms-blob-content-type", ContentType);
            message.Request.Headers.Set("If-None-Match", "*");

            PipelineResponse response = await SendAsync(message, cancellationToken).ConfigureAwait(false);

            return response.Status switch
            {
                201 => true,
                409 when TelemetryBlockOperations.GetErrorCode(response) == "BlobAlreadyExists" => false,
                412 when TelemetryBlockOperations.GetErrorCode(response) == "LeaseIdMissing" => false,
                _ => throw Refused("Creating", name, response)
            };
        }

        /// <summary>
        /// Reads a manifest's content, at most <paramref name="maxSize"/> bytes
        /// </summary>
        /// <param name="name">The manifest's name within the container</param>
        /// <param name="maxSize">The largest manifest read (<see cref="UploadOptions.MaxManifestSize"/>)</param>
        /// <param name="cancellationToken"></param>
        /// <exception cref="InvalidDataException">The manifest is larger than <paramref name="maxSize"/></exception>
        /// <exception cref="ClientResultException">The call was refused, after its retries</exception>
        public async Task<byte[]> ReadAsync(string name, long maxSize, CancellationToken cancellationToken)
        {
            using PipelineMessage message = CreateMessage(name, null, "GET");

            // Read as a stream, so a manifest past the limit is never held whole
            message.BufferResponse = false;

            using PipelineResponse response = await SendAsync(message, cancellationToken).ConfigureAwait(false);

            if (response.Status != 200)
            {
                throw Refused("Reading", name, response);
            }

            if (response.Headers.TryGetValue("Content-Length", out string? length)
                && long.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out long size)
                && size > maxSize)
            {
                throw TooLarge(name, maxSize);
            }

            using Stream content = response.ContentStream ?? Stream.Null;
            using MemoryStream read = new();
            byte[] buffer = new byte[81920];
            int count;

            while ((count = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (read.Length + count > maxSize)
                {
                    throw TooLarge(name, maxSize);
                }

                read.Write(buffer, 0, count);
            }

            return read.ToArray();
        }

        /// <summary>
        /// Saves a manifest's content under its lease, replacing the blob whole or not at all
        /// </summary>
        /// <exception cref="ClientResultException">The call was refused, e.g. the lease was lost, after its retries</exception>
        public async Task SaveAsync(string name, string leaseId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            using PipelineMessage message = CreateMessage(name, null, "PUT");
            message.Request.Content = BinaryContent.Create(new BinaryData(content));
            message.Request.Headers.Set("x-ms-blob-type", "BlockBlob");
            message.Request.Headers.Set("x-ms-blob-content-type", ContentType);
            message.Request.Headers.Set("x-ms-lease-id", leaseId);

            PipelineResponse response = await SendAsync(message, cancellationToken).ConfigureAwait(false);

            if (response.Status != 201)
            {
                throw Refused("Saving", name, response);
            }
        }

        /// <summary>
        /// Leases a manifest for <see cref="LeaseDuration"/>
        /// </summary>
        /// <returns>The lease id; null when another upload holds the manifest (<c>LeaseAlreadyPresent</c>)</returns>
        /// <exception cref="ClientResultException">The call was refused otherwise, after its retries</exception>
        public async Task<string?> AcquireLeaseAsync(string name, CancellationToken cancellationToken)
        {
            string proposed = Guid.NewGuid().ToString();
            PipelineResponse response = await LeaseAsync(name, "acquire", headers =>
            {
                headers.Set("x-ms-lease-duration", ((int)LeaseDuration.TotalSeconds).ToString(CultureInfo.InvariantCulture));
                headers.Set("x-ms-proposed-lease-id", proposed);
            }, cancellationToken).ConfigureAwait(false);

            return response.Status switch
            {
                201 => response.Headers.TryGetValue("x-ms-lease-id", out string? leaseId) ? leaseId : proposed,
                409 when TelemetryBlockOperations.GetErrorCode(response) == "LeaseAlreadyPresent" => null,
                _ => throw Refused("Leasing", name, response)
            };
        }

        /// <summary>
        /// Renews a lease for another <see cref="LeaseDuration"/>
        /// </summary>
        /// <exception cref="ClientResultException">The lease is lost, or the call was refused, after its retries</exception>
        public async Task RenewLeaseAsync(string name, string leaseId, CancellationToken cancellationToken)
        {
            PipelineResponse response = await LeaseAsync(name, "renew", headers => headers.Set("x-ms-lease-id", leaseId), cancellationToken).ConfigureAwait(false);

            if (response.Status != 200)
            {
                throw Refused("Renewing the lease of", name, response);
            }
        }

        /// <summary>
        /// Releases a lease, so another upload can take the manifest at once
        /// </summary>
        /// <exception cref="ClientResultException">The call was refused, after its retries</exception>
        public async Task ReleaseLeaseAsync(string name, string leaseId, CancellationToken cancellationToken)
        {
            PipelineResponse response = await LeaseAsync(name, "release", headers => headers.Set("x-ms-lease-id", leaseId), cancellationToken).ConfigureAwait(false);

            if (response.Status != 200)
            {
                throw Refused("Releasing the lease of", name, response);
            }
        }

        private async Task<PipelineResponse> LeaseAsync(
            string name, string action, Action<PipelineRequestHeaders> setHeaders, CancellationToken cancellationToken)
        {
            using PipelineMessage message = CreateMessage(name, "comp=lease", "PUT");
            message.Request.Headers.Set("x-ms-lease-action", action);
            setHeaders(message.Request.Headers);
            return await SendAsync(message, cancellationToken).ConfigureAwait(false);
        }

        private PipelineMessage CreateMessage(string name, string? query, string method) =>
            pipeline.CreateMessage(new Uri(query is null ? $"{_container}/{name}" : $"{_container}/{name}?{query}"), method);

        private async Task<PipelineResponse> SendAsync(PipelineMessage message, CancellationToken cancellationToken)
        {
            await pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
            return message.ExtractResponse()!;
        }

        private static InvalidDataException TooLarge(string name, long maxSize) =>
            new($"Manifest '{name}' is larger than {nameof(UploadOptions.MaxManifestSize)} ({maxSize} bytes). Nothing of the document was committed.");

        private static ClientResultException Refused(string call, string name, PipelineResponse response)
        {
            string? errorCode = TelemetryBlockOperations.GetErrorCode(response);
            return new(
                $"{call} manifest '{name}' was refused: {response.Status} {errorCode ?? response.ReasonPhrase}. Nothing of the document was committed.{TelemetryBlockOperations.GetHint(errorCode)}",
                response);
        }
    }
}
