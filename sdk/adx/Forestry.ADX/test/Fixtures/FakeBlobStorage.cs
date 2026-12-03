using System.ClientModel.Primitives;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;
using Forestry.Core;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// The Blob Storage calls the client makes
    /// </summary>
    public enum BlobCall
    {
        PutBlock,
        PutBlockList,
        Other
    }

    /// <summary>
    /// A call as the storage received it; <paramref name="Blob"/> is the name within the container
    /// </summary>
    public sealed record RecordedCall(
        BlobCall Call,
        string Blob,
        Uri Uri,
        IReadOnlyDictionary<string, string> Headers,
        int BodyLength);

    /// <summary>
    /// A committed blob: its blocks in the order of its block list
    /// </summary>
    public sealed record CommittedBlob(
        IReadOnlyList<byte[]> Blocks,
        string? ContentType,
        IReadOnlyDictionary<string, string> Metadata)
    {
        /// <summary>
        /// The JSON Lines lines, decompressed from the blob's gzip members
        /// </summary>
        public IReadOnlyList<string> ReadLines() => ReadLines([.. Blocks.SelectMany(block => block)]);

        /// <summary>
        /// The JSON Lines lines of one block, or of several as one file
        /// </summary>
        public static IReadOnlyList<string> ReadLines(byte[] bytes)
        {
            using GZipStream gzip = new(new MemoryStream(bytes), CompressionMode.Decompress);
            using StreamReader reader = new(gzip, Encoding.UTF8);
            return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }
    }

    /// <summary>
    /// Blob Storage in memory, behind System.ClientModel's <see cref="HttpClientPipelineTransport"/>, so tests
    /// exercise the real pipeline without a network (ADX spec 001, research R13, constitution A3)
    /// </summary>
    /// <remarks>
    /// Put Block keeps an uncommitted block; Put Block List commits them, and refuses an existing blob under
    /// <c>If-None-Match: *</c>; anything else is a 400. Calls can be told to fail with <see cref="Fail"/>.
    /// </remarks>
    public sealed class FakeBlobStorage : HttpMessageHandler
    {
        /// <summary>
        /// The container tests upload to
        /// </summary>
        public static readonly Uri Container = new("https://forestry.blob.test/telemetries");

        private readonly Lock _gate = new();
        private readonly List<RecordedCall> _calls = [];
        private readonly List<Failure> _failures = [];
        private readonly Dictionary<string, Dictionary<string, byte[]>> _uncommitted = [];
        private readonly Dictionary<string, CommittedBlob> _blobs = [];

        /// <summary>
        /// Every call received, in order, those told to fail included
        /// </summary>
        public IReadOnlyList<RecordedCall> Calls
        {
            get
            {
                lock (_gate)
                {
                    return [.. _calls];
                }
            }
        }

        /// <summary>
        /// The committed blobs by name within the container: what ADX would see
        /// </summary>
        public IReadOnlyDictionary<string, CommittedBlob> Blobs
        {
            get
            {
                lock (_gate)
                {
                    return new Dictionary<string, CommittedBlob>(_blobs);
                }
            }
        }

        /// <summary>
        /// How many calls of a kind were received
        /// </summary>
        public int Count(BlobCall call) => Calls.Count(c => c.Call == call);

        /// <summary>
        /// Answers calls of a kind with an error: the next <paramref name="times"/> of them, or all when not given
        /// </summary>
        /// <param name="call">The kind of call</param>
        /// <param name="status">The answer's status; 0 for no answer at all</param>
        /// <param name="errorCode">The answer's error code</param>
        /// <param name="times">How many calls fail</param>
        /// <param name="blob">Only calls for blobs with this in their name, if given</param>
        public void Fail(BlobCall call, int status, string errorCode, int times = int.MaxValue, string blob = "")
        {
            lock (_gate)
            {
                _failures.Add(new Failure(call, status, errorCode, blob) { Remaining = times });
            }
        }

        /// <summary>
        /// Client options sending to this storage, whose retries do not wait
        /// </summary>
        public AzureDataExplorerClientOptions CreateOptions() => new()
        {
            Transport = new HttpClientPipelineTransport(new HttpClient(this, disposeHandler: false)),
            RetryPolicy = new ForestryRetryPolicy(maxDelay: TimeSpan.FromMilliseconds(1))
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            byte[] body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            return Answer(request, body);
        }

        private HttpResponseMessage Answer(HttpRequestMessage request, byte[] body)
        {
            Uri uri = request.RequestUri!;
            string blob = uri.AbsolutePath[(Container.AbsolutePath.Length + 1)..];
            Dictionary<string, string> query = uri.Query.TrimStart('?')
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair.ElementAtOrDefault(1) ?? string.Empty));
            Dictionary<string, string> headers = request.Headers.NonValidated
                .Concat(request.Content?.Headers.NonValidated.AsEnumerable() ?? [])
                .ToDictionary(header => header.Key, header => header.Value.ToString(), StringComparer.OrdinalIgnoreCase);
            BlobCall call = (request.Method.Method, query.GetValueOrDefault("comp")) switch
            {
                ("PUT", "block") => BlobCall.PutBlock,
                ("PUT", "blocklist") => BlobCall.PutBlockList,
                _ => BlobCall.Other
            };

            lock (_gate)
            {
                _calls.Add(new RecordedCall(call, blob, uri, headers, body.Length));

                if (_failures.Find(failure => failure.Call == call && failure.Remaining > 0 && blob.Contains(failure.Blob, StringComparison.Ordinal)) is { } failure)
                {
                    failure.Remaining--;
                    return failure.Status == 0 ? throw new HttpRequestException("No answer") : Error(request, failure.Status, failure.ErrorCode);
                }

                return call switch
                {
                    BlobCall.PutBlock => PutBlock(request, blob, query["blockid"], body),
                    BlobCall.PutBlockList => PutBlockList(request, blob, headers, body),
                    _ => Error(request, 400, "InvalidQueryParameterValue")
                };
            }
        }

        private HttpResponseMessage PutBlock(HttpRequestMessage request, string blob, string id, byte[] body)
        {
            if (!_uncommitted.TryGetValue(blob, out Dictionary<string, byte[]>? blocks))
            {
                _uncommitted[blob] = blocks = [];
            }

            // Blob Storage refuses block IDs of different lengths in one blob
            if (blocks.Keys.Any(existing => existing.Length != id.Length))
            {
                return Error(request, 400, "InvalidBlobOrBlock");
            }

            blocks[id] = body;
            return Created(request);
        }

        private HttpResponseMessage PutBlockList(
            HttpRequestMessage request, string blob, Dictionary<string, string> headers, byte[] body)
        {
            if (headers.GetValueOrDefault("If-None-Match") == "*" && _blobs.ContainsKey(blob))
            {
                return Error(request, 409, "BlobAlreadyExists");
            }

            string[] ids = [.. XElement.Load(new MemoryStream(body)).Elements("Latest").Select(latest => latest.Value)];
            Dictionary<string, byte[]> blocks = _uncommitted.GetValueOrDefault(blob) ?? [];

            if (!ids.All(blocks.ContainsKey))
            {
                return Error(request, 400, "InvalidBlockList");
            }

            const string Metadata = "x-ms-meta-";
            _blobs[blob] = new CommittedBlob(
                [.. ids.Select(id => blocks[id])],
                headers.GetValueOrDefault("x-ms-blob-content-type"),
                headers.Where(header => header.Key.StartsWith(Metadata, StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(header => header.Key[Metadata.Length..], header => header.Value, StringComparer.OrdinalIgnoreCase));
            _uncommitted.Remove(blob);
            return Created(request);
        }

        private static HttpResponseMessage Created(HttpRequestMessage request) =>
            new(HttpStatusCode.Created) { RequestMessage = request, Content = new ByteArrayContent([]) };

        private static HttpResponseMessage Error(HttpRequestMessage request, int status, string errorCode)
        {
            HttpResponseMessage response = new((HttpStatusCode)status)
            {
                RequestMessage = request,
                Content = new StringContent($"<Error><Code>{errorCode}</Code></Error>", Encoding.UTF8, "application/xml")
            };
            response.Headers.Add("x-ms-error-code", errorCode);
            return response;
        }

        private sealed record Failure(BlobCall Call, int Status, string ErrorCode, string Blob)
        {
            public int Remaining { get; set; }
        }
    }
}
