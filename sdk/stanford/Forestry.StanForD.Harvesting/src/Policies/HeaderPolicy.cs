using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// The header never comes out; it is kept until the document ends so every stem and log can take
    /// its creation date
    /// </summary>
    internal sealed class HeaderPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);
            telemetry.Keep(Lifetime.UntilEnd);
            next(telemetry);
        }
    }
}
