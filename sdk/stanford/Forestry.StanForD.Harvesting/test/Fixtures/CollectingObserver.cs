using System.Text;
using Forestry.Serialization;
using Forestry.Serialization.JsonLines;
using Forestry.Serialization.Observing;
using Forestry.Serialization.Writing;

namespace Forestry.StanForD.Harvesting.Tests.Fixtures
{
    /// <summary>
    /// The example of serialization spec 006 US5 (tasks.md T041, C6): an observer written as a client would, building
    /// its own collections from a deserialization. One JSON Lines collection per telemetry type, each a
    /// <see cref="BoundedTelemetryStream"/> over a buffer it keeps; on completion every collection is sealed
    /// (the collection stream completed), on an error every collection is abandoned (completed with the error)
    /// </summary>
    /// <remarks>
    /// Collections, and how telemetries are grouped into them, are the client's: Forestry.Serialization only lets it
    /// observe the deserialization. A real client would keep its buffers in files, group by partition too, and hand
    /// sealed collections to its pipeline (e.g. a blob upload).
    /// </remarks>
    /// <param name="options">JSON Lines options with the telemetry types added</param>
    public sealed class CollectingObserver(SerializeJsonLinesOptions options) : IAsyncObserver<Telemetry>
    {
        private readonly Dictionary<Type, (MemoryStream Buffer, BoundedTelemetryStream Collection)> _open = [];

        /// <summary>
        /// Sealed collections, by telemetry type: their bytes
        /// </summary>
        public Dictionary<Type, byte[]> Sealed { get; } = [];

        /// <summary>
        /// Telemetry types whose collection was abandoned
        /// </summary>
        public List<Type> Abandoned { get; } = [];

        /// <summary>
        /// The lines of the sealed collection of <typeparamref name="TTelemetry"/>, or none
        /// </summary>
        public string[] Lines<TTelemetry>() where TTelemetry : Telemetry =>
            Sealed.TryGetValue(typeof(TTelemetry), out byte[]? bytes)
                ? Encoding.UTF8.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries)
                : [];

        public async ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken)
        {
            Type type = value.GetType();

            if (!_open.TryGetValue(type, out (MemoryStream Buffer, BoundedTelemetryStream Collection) open))
            {
                MemoryStream buffer = new();
                open = (buffer, new BoundedTelemetryStream(buffer, new TelemetryBounds { LeaveOpen = true }));
                _open.Add(type, open);
            }

            await TelemetrySerialization.SerializeAsync(value, open.Collection, options, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            foreach ((Type type, (MemoryStream buffer, BoundedTelemetryStream collection)) in _open)
            {
                await collection.CompleteAsync().ConfigureAwait(false);
                Sealed.Add(type, buffer.ToArray());
            }

            _open.Clear();
        }

        public async ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken)
        {
            foreach ((Type type, (_, BoundedTelemetryStream collection)) in _open)
            {
                await collection.CompleteAsync(error).ConfigureAwait(false);
                Abandoned.Add(type);
            }

            _open.Clear();
        }
    }
}
