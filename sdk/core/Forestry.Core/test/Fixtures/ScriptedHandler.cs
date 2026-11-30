using System.ClientModel.Primitives;
using System.Net;
using System.Net.Http.Headers;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// One answer of a <see cref="ScriptedHandler"/>: a status with optional headers and body, or an
    /// exception to throw instead of answering (Core spec 001, research R8)
    /// </summary>
    public sealed record ScriptStep(
        HttpStatusCode Status,
        IReadOnlyDictionary<string, string>? Headers = null,
        string? Body = null,
        Exception? Exception = null)
    {
        /// <summary>
        /// Answers with a status, and headers given as name and value pairs
        /// </summary>
        public static ScriptStep Answer(int status, params (string Name, string Value)[] headers) =>
            new((HttpStatusCode)status, headers.Length == 0 ? null : headers.ToDictionary(h => h.Name, h => h.Value));

        /// <summary>
        /// Throws instead of answering, e.g. an <see cref="HttpRequestException"/> for a network failure
        /// </summary>
        public static ScriptStep Throw(Exception exception) => new(default, Exception: exception);
    }

    /// <summary>
    /// A request as the handler received it
    /// </summary>
    public sealed record RecordedRequest(
        string Method,
        Uri? Uri,
        IReadOnlyDictionary<string, string> Headers,
        byte[] Body);

    /// <summary>
    /// An <see cref="HttpMessageHandler"/> answering each send from a script, in order; the last step
    /// repeats when the script runs out. Put behind System.ClientModel's
    /// <see cref="HttpClientPipelineTransport"/>, so tests exercise the real transport without a network
    /// (Core spec 001, research R8, constitution A3).
    /// </summary>
    public sealed class ScriptedHandler : HttpMessageHandler
    {
        public ScriptedHandler(params ScriptStep[] steps)
        {
            if (steps.Length == 0)
            {
                throw new ArgumentException("A script needs at least one step", nameof(steps));
            }
            _steps = steps;
        }

        private readonly ScriptStep[] _steps;
        private readonly List<RecordedRequest> _requests = [];
        private readonly object _gate = new();

        /// <summary>
        /// How many sends the handler received
        /// </summary>
        public int Sends
        {
            get
            {
                lock (_gate)
                {
                    return _requests.Count;
                }
            }
        }

        /// <summary>
        /// Every request received, in order
        /// </summary>
        public IReadOnlyList<RecordedRequest> Requests
        {
            get
            {
                lock (_gate)
                {
                    return [.. _requests];
                }
            }
        }

        /// <summary>
        /// Pipeline options whose transport sends through a new handler with this script
        /// </summary>
        public static (ClientPipelineOptions Options, ScriptedHandler Handler) CreateOptions(params ScriptStep[] steps)
        {
            ScriptedHandler handler = new(steps);
            ClientPipelineOptions options = new()
            {
                Transport = new HttpClientPipelineTransport(new HttpClient(handler))
            };
            return (options, handler);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Answer(request, cancellationToken));

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Answer(request, cancellationToken);

        private HttpResponseMessage Answer(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ScriptStep step;
            lock (_gate)
            {
                _requests.Add(Record(request));
                step = _steps[Math.Min(_requests.Count, _steps.Length) - 1];
            }
            if (step.Exception is not null)
            {
                throw step.Exception;
            }
            HttpResponseMessage response = new(step.Status)
            {
                RequestMessage = request,
                Content = new StringContent(step.Body ?? string.Empty)
            };
            if (step.Headers is not null)
            {
                foreach ((string name, string value) in step.Headers)
                {
                    response.Headers.TryAddWithoutValidation(name, value);
                }
            }
            return response;
        }

        private static RecordedRequest Record(HttpRequestMessage request)
        {
            Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
            void Add(HttpHeadersNonValidated values)
            {
                foreach (KeyValuePair<string, HeaderStringValues> header in values)
                {
                    headers[header.Key] = string.Join(", ", header.Value);
                }
            }
            Add(request.Headers.NonValidated);
            if (request.Content is not null)
            {
                Add(request.Content.Headers.NonValidated);
            }
            byte[] body = request.Content?.ReadAsByteArrayAsync().GetAwaiter().GetResult() ?? [];
            return new RecordedRequest(request.Method.Method, request.RequestUri, headers, body);
        }
    }
}
