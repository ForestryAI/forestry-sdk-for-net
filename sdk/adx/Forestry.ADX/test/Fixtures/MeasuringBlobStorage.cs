using System.ClientModel.Primitives;
using System.Net;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Accepts every call and keeps nothing, so what is measured is the client's memory: the live heap, taken at every
    /// block while the document is being read
    /// </summary>
    public sealed class MeasuringBlobStorage : HttpMessageHandler
    {
        /// <summary>
        /// The largest live heap at any block
        /// </summary>
        public long PeakBytes { get; private set; }

        public int Blocks { get; private set; }

        public AzureDataExplorerClientOptions CreateOptions() => new()
        {
            Transport = new HttpClientPipelineTransport(new HttpClient(this))
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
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
