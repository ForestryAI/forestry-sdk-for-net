using System.ClientModel.Primitives;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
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
        PutBlob,
        GetBlob,
        Lease,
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
        int BodyLength,
        DateTimeOffset At = default);

    /// <summary>
    /// A committed blob: its blocks in the order of its block list
    /// </summary>
    public sealed record CommittedBlob(
        IReadOnlyList<byte[]> Blocks,
        string? ContentType,
        IReadOnlyDictionary<string, string> Metadata)
    {
        /// <summary>
        /// The blob's content: its blocks one after the other
        /// </summary>
        public byte[] Content => [.. Blocks.SelectMany(block => block)];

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
    /// <c>If-None-Match: *</c>. Put Blob, Get Blob and Lease Blob behave as Blob Storage's for the manifests (ADX spec 003,
    /// research R6): a leased blob is written only with its lease id, and leases expire on <see cref="Time"/>. Anything
    /// else is a 400. Calls can be told to fail with <see cref="Fail"/>.
    /// </remarks>
    public sealed partial class FakeBlobStorage(TimeProvider? time = null) : HttpMessageHandler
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
        private readonly Dictionary<string, Lease> _leases = [];

        /// <summary>
        /// The clock leases expire on; the same clock the client's options get from <see cref="CreateOptions"/>
        /// </summary>
        private readonly List<(BlobCall Call, TimeSpan Duration, string Blob, string? LeaseAction, string? Header)> _slow = [];

        public TimeProvider Time { get; } = time ?? TimeProvider.System;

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
        /// A blob's content as JSON, e.g. a manifest; null when there is no such blob
        /// </summary>
        public JsonDocument? ReadJson(string blob)
        {
            lock (_gate)
            {
                return _blobs.TryGetValue(blob, out CommittedBlob? committed) ? JsonDocument.Parse(committed.Content) : null;
            }
        }

        /// <summary>
        /// Puts a blob in place, as if an earlier upload had saved it, e.g. a manifest
        /// </summary>
        public void Seed(string blob, byte[] content, string contentType = "application/json")
        {
            lock (_gate)
            {
                _blobs[blob] = new CommittedBlob([content], contentType, new Dictionary<string, string>());
            }
        }

        /// <summary>
        /// Whether a blob holds a lease that has not expired
        /// </summary>
        public bool IsLeased(string blob)
        {
            lock (_gate)
            {
                return ActiveLease(blob) is not null;
            }
        }

        /// <summary>
        /// Leases a blob as another upload would, e.g. to make the client wait; returns the lease id
        /// </summary>
        /// <param name="blob">The blob, created empty when missing</param>
        /// <param name="duration">How long the lease lasts; null for an infinite lease</param>
        public string Hold(string blob, TimeSpan? duration = null)
        {
            lock (_gate)
            {
                if (!_blobs.ContainsKey(blob))
                {
                    _blobs[blob] = new CommittedBlob([], null, new Dictionary<string, string>());
                }

                string id = Guid.NewGuid().ToString();
                _leases[blob] = new Lease(id, duration is { } d ? Time.GetUtcNow() + d : null, duration);
                return id;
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
        /// <param name="skip">How many matching calls pass before the failures start</param>
        /// <param name="leaseAction">Only Lease Blob calls of this action, e.g. <c>renew</c>, if given</param>
        public void Fail(BlobCall call, int status, string errorCode, int times = int.MaxValue, string blob = "", int skip = 0, string? leaseAction = null)
        {
            lock (_gate)
            {
                _failures.Add(new Failure(call, status, errorCode, blob, leaseAction) { Remaining = times, Skip = skip });
            }
        }

        /// <summary>
        /// Makes calls of a kind take <paramref name="duration"/> on the fake's clock before they are answered, so the
        /// client's timings can be checked (ADX spec 004, US5)
        /// </summary>
        /// <param name="call">The kind of call</param>
        /// <param name="duration">How long each takes</param>
        /// <param name="blob">Only calls for blobs with this in their name, if given</param>
        /// <param name="leaseAction">Only Lease Blob calls of this action, e.g. <c>release</c>, if given</param>
        /// <param name="header">Only calls carrying this header, e.g. <c>x-ms-lease-id</c> for a manifest's save and not its
        /// creation, if given</param>
        public void Slow(BlobCall call, TimeSpan duration, string blob = "", string? leaseAction = null, string? header = null)
        {
            lock (_gate)
            {
                _slow.Add((call, duration, blob, leaseAction, header));
            }
        }

        /// <summary>
        /// Client options sending to this storage, whose retries do not wait
        /// </summary>
        public AzureDataExplorerClientOptions CreateOptions()
        {
            AzureDataExplorerClientOptions options = new()
            {
                Transport = new HttpClientPipelineTransport(new HttpClient(this, disposeHandler: false)),
                RetryPolicy = new ForestryRetryPolicy(maxDelay: TimeSpan.FromMilliseconds(1))
            };

            UseClock(options);
            return options;
        }

        /// <summary>
        /// Gives the client the fake's clock (<c>FakeBlobStorage.Clock.cs</c>), where the test project sees Forestry.ADX's
        /// internals; projects linking only this file, such as the samples' tests, keep the system clock
        /// </summary>
        partial void UseClock(AzureDataExplorerClientOptions options);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            byte[] body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            TimeSpan delay = Delay(request);

            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, Time, cancellationToken);
            }

            return Answer(request, body);
        }

        /// <summary>
        /// How long a request takes before its answer (<see cref="Slow"/>)
        /// </summary>
        private TimeSpan Delay(HttpRequestMessage request)
        {
            string blob = request.RequestUri!.AbsolutePath[(Container.AbsolutePath.Length + 1)..];
            string query = request.RequestUri.Query;
            BlobCall call = (request.Method.Method, query) switch
            {
                ("PUT", _) when query.Contains("comp=blocklist", StringComparison.Ordinal) => BlobCall.PutBlockList,
                ("PUT", _) when query.Contains("comp=block", StringComparison.Ordinal) => BlobCall.PutBlock,
                ("PUT", _) when query.Contains("comp=lease", StringComparison.Ordinal) => BlobCall.Lease,
                ("PUT", _) when !query.Contains("comp=", StringComparison.Ordinal) => BlobCall.PutBlob,
                ("GET", _) when !query.Contains("comp=", StringComparison.Ordinal) => BlobCall.GetBlob,
                _ => BlobCall.Other
            };
            string? action = request.Headers.TryGetValues("x-ms-lease-action", out IEnumerable<string>? values) ? values.FirstOrDefault() : null;

            lock (_gate)
            {
                return _slow
                    .Where(slow => slow.Call == call && blob.Contains(slow.Blob, StringComparison.Ordinal) && (slow.LeaseAction is null || slow.LeaseAction == action)
                        && (slow.Header is null || request.Headers.Contains(slow.Header)))
                    .Select(slow => slow.Duration)
                    .DefaultIfEmpty(TimeSpan.Zero)
                    .Max();
            }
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
                ("PUT", "lease") => BlobCall.Lease,
                ("PUT", null) => BlobCall.PutBlob,
                ("GET", null) => BlobCall.GetBlob,
                _ => BlobCall.Other
            };

            lock (_gate)
            {
                _calls.Add(new RecordedCall(call, blob, uri, headers, body.Length, Time.GetUtcNow()));

                if (_failures.Find(failure => failure.Call == call && failure.Remaining > 0 && blob.Contains(failure.Blob, StringComparison.Ordinal)
                        && (failure.LeaseAction is null || failure.LeaseAction == headers.GetValueOrDefault("x-ms-lease-action"))) is { } failure
                    && failure.Skip-- <= 0)
                {
                    failure.Remaining--;
                    return failure.Status == 0 ? throw new HttpRequestException("No answer") : Error(request, failure.Status, failure.ErrorCode);
                }

                return call switch
                {
                    BlobCall.PutBlock => PutBlock(request, blob, query["blockid"], body),
                    BlobCall.PutBlockList => PutBlockList(request, blob, headers, body),
                    BlobCall.PutBlob => PutBlob(request, blob, headers, body),
                    BlobCall.GetBlob => GetBlob(request, blob),
                    BlobCall.Lease => LeaseBlob(request, blob, headers),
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

        private HttpResponseMessage PutBlob(HttpRequestMessage request, string blob, Dictionary<string, string> headers, byte[] body)
        {
            // A leased blob is written only with its lease id; an unleased one refuses a lease id. Blob Storage checks
            // the lease before If-None-Match: a create (If-None-Match: *) of a blob another holds is 412 LeaseIdMissing,
            // not 409 BlobAlreadyExists (ADX spec 004, found on a real account at T043)
            string? given = headers.GetValueOrDefault("x-ms-lease-id");
            string? refusal = (ActiveLease(blob), given) switch
            {
                (null, null) => null,
                (null, _) => "LeaseNotPresentWithBlobOperation",
                (_, null) => "LeaseIdMissing",
                ({ } lease, _) when lease.Id != given => "LeaseIdMismatchWithBlobOperation",
                _ => null
            };

            if (refusal is not null)
            {
                return Error(request, 412, refusal);
            }

            if (headers.GetValueOrDefault("If-None-Match") == "*" && _blobs.ContainsKey(blob))
            {
                return Error(request, 409, "BlobAlreadyExists");
            }

            _blobs[blob] = new CommittedBlob(
                [body],
                headers.GetValueOrDefault("x-ms-blob-content-type") ?? headers.GetValueOrDefault("Content-Type"),
                new Dictionary<string, string>());
            return Created(request);
        }

        private HttpResponseMessage GetBlob(HttpRequestMessage request, string blob)
        {
            if (!_blobs.TryGetValue(blob, out CommittedBlob? committed))
            {
                return Error(request, 404, "BlobNotFound");
            }

            ByteArrayContent content = new(committed.Content);
            content.Headers.TryAddWithoutValidation("Content-Type", committed.ContentType ?? "application/octet-stream");
            return new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = content };
        }

        private HttpResponseMessage LeaseBlob(HttpRequestMessage request, string blob, Dictionary<string, string> headers)
        {
            if (!_blobs.ContainsKey(blob))
            {
                return Error(request, 404, "BlobNotFound");
            }

            Lease? active = ActiveLease(blob);
            string? given = headers.GetValueOrDefault("x-ms-lease-id");

            switch (headers.GetValueOrDefault("x-ms-lease-action"))
            {
                case "acquire":
                    if (active is not null && active.Id != headers.GetValueOrDefault("x-ms-proposed-lease-id"))
                    {
                        return Error(request, 409, "LeaseAlreadyPresent");
                    }

                    if (!int.TryParse(headers.GetValueOrDefault("x-ms-lease-duration"), out int seconds) || (seconds != -1 && seconds is < 15 or > 60))
                    {
                        return Error(request, 400, "InvalidHeaderValue");
                    }

                    string id = headers.GetValueOrDefault("x-ms-proposed-lease-id") ?? Guid.NewGuid().ToString();
                    _leases[blob] = new Lease(id, seconds == -1 ? null : Time.GetUtcNow() + TimeSpan.FromSeconds(seconds), TimeSpan.FromSeconds(seconds));
                    return WithLease(Created(request), id);

                case "renew":
                    // An expired lease is renewed when nobody else took the blob meanwhile, as in Blob Storage
                    if (!_leases.TryGetValue(blob, out Lease? held))
                    {
                        return Error(request, 409, "LeaseNotPresentWithLeaseOperation");
                    }

                    if (held.Id != given)
                    {
                        return Error(request, 409, "LeaseIdMismatchWithLeaseOperation");
                    }

                    _leases[blob] = held with { Expires = held.Duration is { } duration && duration > TimeSpan.Zero ? Time.GetUtcNow() + duration : null };
                    return WithLease(Ok(request), held.Id);

                case "release":
                    if (!_leases.TryGetValue(blob, out Lease? released))
                    {
                        return Error(request, 409, "LeaseNotPresentWithLeaseOperation");
                    }

                    if (released.Id != given)
                    {
                        return Error(request, 409, "LeaseIdMismatchWithLeaseOperation");
                    }

                    _leases.Remove(blob);
                    return Ok(request);

                default:
                    return Error(request, 400, "InvalidHeaderValue");
            }
        }

        private Lease? ActiveLease(string blob) =>
            _leases.TryGetValue(blob, out Lease? lease) && (lease.Expires is null || lease.Expires > Time.GetUtcNow()) ? lease : null;

        private static HttpResponseMessage WithLease(HttpResponseMessage response, string id)
        {
            response.Headers.Add("x-ms-lease-id", id);
            return response;
        }

        private static HttpResponseMessage Ok(HttpRequestMessage request) =>
            new(HttpStatusCode.OK) { RequestMessage = request, Content = new ByteArrayContent([]) };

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

        /// <summary>
        /// A lease: its id, when it expires (null: never) and how long a renewal extends it
        /// </summary>
        private sealed record Lease(string Id, DateTimeOffset? Expires, TimeSpan? Duration = null);

        private sealed record Failure(BlobCall Call, int Status, string ErrorCode, string Blob, string? LeaseAction)
        {
            public int Skip { get; set; }

            public int Remaining { get; set; }
        }
    }
}
