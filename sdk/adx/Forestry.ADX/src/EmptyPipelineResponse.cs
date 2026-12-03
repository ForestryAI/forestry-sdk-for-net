using System.ClientModel.Primitives;
using System.Diagnostics.CodeAnalysis;

namespace Forestry.ADX
{
    /// <summary>
    /// The response of an upload that sent nothing, since its document had no telemetries to upload: a
    /// <c>ClientResult</c> cannot be created without one
    /// </summary>
    internal sealed class EmptyPipelineResponse : PipelineResponse
    {
        public override int Status => 204;

        public override string ReasonPhrase => "No Content";

        protected override PipelineResponseHeaders HeadersCore { get; } = new NoHeaders();

        public override Stream? ContentStream { get; set; }

        public override BinaryData Content { get; } = BinaryData.Empty;

        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => Content;

        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => new(Content);

        public override void Dispose()
        {
        }

        private sealed class NoHeaders : PipelineResponseHeaders
        {
            public override IEnumerator<KeyValuePair<string, string>> GetEnumerator() =>
                Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();

            public override bool TryGetValue(string name, [NotNullWhen(true)] out string? value)
            {
                value = null;
                return false;
            }

            public override bool TryGetValues(string name, [NotNullWhen(true)] out IEnumerable<string>? values)
            {
                values = null;
                return false;
            }
        }
    }
}
