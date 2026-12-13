using Forestry.Serialization;
using Forestry.Serialization.Observing;

namespace Forestry.ADX
{
    /// <summary>
    /// Deserialize options of the client's own, with the factory that gives an upload its observer. One upload uses them
    /// at a time: options with enumeration policies cannot read two documents at once
    /// </summary>
    internal sealed class ObservedDeserialization
    {
        /// <exception cref="InvalidOperationException">The options were used before</exception>
        public ObservedDeserialization(DeserializeOptions options)
        {
            if (options.IsReadOnly || options.AsyncObservers.Any(factory => factory.Target is ObservedDeserialization))
            {
                throw new InvalidOperationException(
                    $"{nameof(UploadOptions)}.{nameof(UploadOptions.CreateDeserializeOptions)} returned options that were used before. It must create new ones each time.");
            }

            options.AsyncObservers.Add(GetObserver);
            Options = options;
        }

        public DeserializeOptions Options { get; }

        /// <summary>
        /// The observer of the upload using the options: its <see cref="TelemetryObserver"/>, or the
        /// <see cref="IdentityObserver"/> wrapping it
        /// </summary>
        public IAsyncObserver<Telemetry>? Observer { get; set; }

        private IAsyncObserver<Telemetry>? GetObserver() => Observer;
    }
}
