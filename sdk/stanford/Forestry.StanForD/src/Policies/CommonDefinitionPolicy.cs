using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Policies {
    /// <summary>
    /// A common definition (object, species group, operator, product) never comes out; it is kept in
    /// the deserialization context until the document ends, so the metrics after it can find it by its key. It is
    /// context-only, so it has no identification of its own
    /// </summary>
    /// <typeparam name="TDefinition">The definition's telemetry type</typeparam>
    /// <param name="keyMember">The definition's key member, e.g. <c>nameof(ObjectDefinition.ObjectKey)</c></param>
    internal sealed class CommonDefinitionPolicy<TDefinition>(string keyMember) : EnumerationPolicy
        where TDefinition : Telemetry
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">The definition has no key</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            if (!telemetry.IsSet(keyMember))
            {
                throw new InvalidDataException($"A {typeof(TDefinition).Name} has no {keyMember}.");
            }

            telemetry.Enumerate(false);
            telemetry.Keep(Lifetime.UntilEnd);

            next(telemetry);
        }
    }
}
