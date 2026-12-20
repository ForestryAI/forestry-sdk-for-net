using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// The root never comes out: it stays open around the partial loads, where the policies find it as an ancestor
    /// </summary>
    internal sealed class ContextOnlyPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);
            next(telemetry);
        }
    }

    /// <summary>
    /// A load never comes out: it stays open around its partial loads, where the policies find it as an ancestor. It
    /// warns about a missing operator or load number, once however many partial loads it has
    /// </summary>
    /// <param name="options">What a load without them does; <see cref="PartialLoadTripPolicy"/> fails, before any of its
    /// partial loads comes out</param>
    internal sealed class LoadPolicy(ForwardingOptions options) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            if (options.OperatorMissing == PolicyReaction.Warn && telemetry.Telemetry.AsType<Load>().OperatorKey == 0)
            {
                StanForDContext.WarnRequiredValueMissing(telemetry, context, nameof(Load.OperatorKey));
            }

            if (options.LoadNumberMissing == PolicyReaction.Warn && telemetry.Telemetry.AsType<Load>().LoadNumber == 0)
            {
                StanForDContext.WarnRequiredValueMissing(telemetry, context, nameof(Load.LoadNumber));
            }

            telemetry.Enumerate(false);
            next(telemetry);
        }
    }

    /// <summary>
    /// Warns about a machine without a user id, once per document, when the machine completes
    /// </summary>
    /// <param name="missing">What a machine without one does; <see cref="PartialLoadTripPolicy"/> fails, at the first
    /// partial load</param>
    internal sealed class MachineUserIDPolicy(PolicyReaction missing) : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            if (missing == PolicyReaction.Warn && string.IsNullOrEmpty(telemetry.Telemetry.AsType<Machine>().MachineUserID))
            {
                StanForDContext.WarnRequiredValueMissing(telemetry, context, nameof(Machine.MachineUserID));
            }

            next(telemetry);
        }
    }

    /// <summary>
    /// The header never comes out; it is kept until the document ends so every metric can take its creation date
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

    /// <summary>
    /// A landing or a delivery never comes out; it is kept until the document ends, so the partial loads after it can
    /// find it by its key
    /// </summary>
    /// <typeparam name="TDefinition">The definition's telemetry type</typeparam>
    /// <param name="key">Reads the definition's key</param>
    /// <param name="keyMember">The definition's key member, e.g. <c>nameof(LocationDefinition.LocationKey)</c></param>
    internal sealed class DefinitionPolicy<TDefinition>(Func<TDefinition, int> key, string keyMember) : EnumerationPolicy
        where TDefinition : Telemetry
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">The definition has no key</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            ForwardingContext.Require(key(telemetry.Telemetry.AsType<TDefinition>()), keyMember, $"A {typeof(TDefinition).Name}");

            telemetry.Enumerate(false);
            telemetry.Keep(Lifetime.UntilEnd);

            next(telemetry);
        }
    }
}
