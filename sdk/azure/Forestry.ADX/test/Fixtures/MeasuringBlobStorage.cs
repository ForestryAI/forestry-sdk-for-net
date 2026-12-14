using System.ClientModel.Primitives;
using System.Net;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Accepts every call and keeps nothing but manifests, so what is measured is the client's memory: the live heap,
    /// taken at every block while the document is being read. Manifests are created, leased, read and saved as Blob
    /// Storage would (ADX spec 003, SC-006); a manifest is saved only after the blocks, so it is not in the measure
    /// </summary>
    public sealed class MeasuringBlobStorage : HttpMessageHandler
    {
        /// <summary>
        /// The largest live heap at any block
        /// </summary>
        public long PeakBytes { get; private set; }

        public int Blocks { get; private set; }

        private readonly Dictionary<string, byte[]> _manifests = [];

        public AzureDataExplorerClientOptions CreateOptions() => new()
        {
            Transport = new HttpClientPipelineTransport(new HttpClient(this))
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;

            if (path.Contains("/manifest/", StringComparison.Ordinal))
            {
                return await ManifestAsync(request, path, cancellationToken);
            }

            await request.Content!.CopyToAsync(Stream.Null, cancellationToken);

            if (request.RequestUri!.Query.Contains("comp=block&", StringComparison.Ordinal))
            {
                Blocks++;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                PeakBytes = Math.Max(PeakBytes, GC.GetTotalMemory(forceFullCollection: true));
            }

            return new HttpResponseMessage(HttpStatusCode.Created) { RequestMessage = request, Content = new ByteArrayContent([]) };
        }

        private async Task<HttpResponseMessage> ManifestAsync(HttpRequestMessage request, string path, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Query.Contains("comp=lease", StringComparison.Ordinal))
            {
                bool acquire = request.Headers.GetValues("x-ms-lease-action").Single() == "acquire";
                return new HttpResponseMessage(acquire ? HttpStatusCode.Created : HttpStatusCode.OK) { RequestMessage = request, Content = new ByteArrayContent([]) };
            }

            if (request.Method == HttpMethod.Get)
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new ByteArrayContent(_manifests[path]) };
            }

            if (request.Headers.TryGetValues("If-None-Match", out IEnumerable<string>? match) && match.Single() == "*" && _manifests.ContainsKey(path))
            {
                HttpResponseMessage exists = new(HttpStatusCode.Conflict) { RequestMessage = request, Content = new ByteArrayContent([]) };
                exists.Headers.Add("x-ms-error-code", "BlobAlreadyExists");
                return exists;
            }

            _manifests[path] = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created) { RequestMessage = request, Content = new ByteArrayContent([]) };
        }

        /// <summary>
        /// The live heap a manifest of <paramref name="keys"/> keys takes, as an upload holds it: the margin an
        /// identification adds to the memory tests (ADX spec 003, SC-006)
        /// </summary>
        /// <param name="keys">How many keys</param>
        /// <param name="fingerprint">A fingerprint as long as the identification's; each key gets its own copy, as each
        /// telemetry gives its own</param>
        public static long ManifestBytes(int keys, string? fingerprint)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            long before = GC.GetTotalMemory(forceFullCollection: true);
            Manifest manifest = new("measure", ["scope"]);

            for (int key = 1; key <= keys; key++)
            {
                manifest.Add(key.ToString(System.Globalization.CultureInfo.InvariantCulture), fingerprint is null ? null : new string(fingerprint));
            }

            long after = GC.GetTotalMemory(forceFullCollection: true);
            GC.KeepAlive(manifest);
            return after - before;
        }
    }

    /// <summary>
    /// The live heap is the whole process's, so memory tests never run beside other tests
    /// </summary>
    [Xunit.CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class MemoryCollection
    {
        public const string Name = "Memory";
    }
}
