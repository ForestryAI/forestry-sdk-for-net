using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Forwarding.Policies
{
    /// <summary>
    /// An object's end date comes out as an <see cref="ObjectEnd"/>, with its object and machine copied on (FR-010, R40).
    /// An empty one says nothing, and one in another message, e.g. a harvester's, is not about forwarding: neither comes
    /// out
    /// </summary>
    /// <param name="options">What a machine without a user id does, and how the <c>Id</c> is built;
    /// <see cref="MachineUserIDPolicy"/> warns</param>
    internal sealed class ObjectEndPolicy(ForwardingOptions options) : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine key, object key or creation date, or no machine user id when
        /// configured to fail (FR-013)</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            ObjectEnd end = telemetry.Telemetry.AsType<ObjectEnd>();

            if (end.EndDate == default
                || !context.Telemetries<ForwardedProductionHeader>().Any()
                || ForwardingContext.Enclosing<ObjectDefinition>(telemetry, context) is not { } enclosing)
            {
                telemetry.Enumerate(false);
                next(telemetry);
                return;
            }

            ObjectDefinition definition = enclosing.Telemetry.AsType<ObjectDefinition>();
            ForwardingContext.Require(definition.ObjectKey, nameof(ObjectDefinition.ObjectKey), $"An {nameof(ObjectDefinition)} with an {nameof(ObjectEnd.EndDate)}");
            string what = $"The {nameof(ObjectEnd.EndDate)} of {nameof(ObjectDefinition)} {definition.ObjectKey}";

            telemetry.Set(nameof(ObjectEnd.EndDate), end.EndDate.ToUniversalTime());
            telemetry.Set(nameof(ObjectEnd.StartDate), definition.StartDate is { } start && start != default ? start.ToUniversalTime() : (DateTimeOffset?)null);
            telemetry.Set(nameof(ObjectEnd.ForwardingCreationTime), ForwardingContext.CreationTime(context, what));

            telemetry.Set(nameof(ObjectEnd.ObjectKey), definition.ObjectKey);
            telemetry.SetText(nameof(ObjectEnd.OperationalContractNumber), definition.ContractNumber);
            telemetry.SetText(nameof(ObjectEnd.ObjectName), definition.ObjectName);
            telemetry.SetText(nameof(ObjectEnd.ObjectUserID), definition.ObjectUserID);

            Machine machine = ForwardingContext.Machine(telemetry, context, what, options);
            telemetry.Set(nameof(ObjectEnd.MachineKey), StanForDContext.MachineKey(telemetry, context, what));
            telemetry.SetText(nameof(ObjectEnd.MachineUserID), machine.MachineUserID);
            telemetry.SetText(nameof(ObjectEnd.MachineOwnerID), machine.MachineOwnerID);
            telemetry.SetText(nameof(ObjectEnd.LoggingContractorBusinessID), machine.LoggingContractorBusinessID);

            // Last: the identification sees every member (R47)
            telemetry.Set(nameof(ObjectEnd.Id), options.MetricIdentification.ObjectEndId(end));

            next(telemetry);
        }
    }
}
