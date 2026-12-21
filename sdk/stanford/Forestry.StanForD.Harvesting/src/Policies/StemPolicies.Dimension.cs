using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A stem's dimensions, from its definitions and its machine: its operational contract number, machine user id and
    /// machine key among them (spec 003, FR-002). Its object, species group and operator keys must refer to definitions
    /// earlier in the document
    /// </summary>
    internal sealed class StemDimensionPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No stem key, no machine key, no machine user id, no object key, or a reference
        /// to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Stem stem = telemetry.Telemetry.AsType<Stem>();

            if (stem.StemKey == 0)
            {
                throw new InvalidDataException($"A {nameof(Stem)} cannot be identified: its {nameof(Stem.StemKey)} is missing, empty or 0.");
            }

            string what = $"Stem {stem.StemKey}";
            string machineKey = StanForDContext.MachineKey(telemetry, context, what);
            string machineUserId = StanForDContext.MachineUserID(telemetry, context, what);

            StanForDContext.RequireDefinition<ObjectDefinition>(telemetry, context, what, nameof(Stem.ObjectKey), stem.ObjectKey, definition => definition.ObjectKey);
            StanForDContext.RequireDefinition<SpeciesGroupDefinition>(telemetry, context, what, nameof(Stem.SpeciesGroupKey), stem.SpeciesGroupKey, definition => definition.SpeciesGroupKey);
            StanForDContext.RequireDefinition<OperatorDefinition>(telemetry, context, what, nameof(Stem.OperatorKey), stem.OperatorKey, definition => definition.OperatorKey);

            telemetry.Set(nameof(Stem.MachineKey), machineKey);
            telemetry.SetText(nameof(Stem.OperationalContractNumber), HarvestingContext.Contract(telemetry, context, what));
            telemetry.SetText(nameof(Stem.MachineUserID), machineUserId);

            Dimensions.FromStem(telemetry, telemetry, context, what);
            next(telemetry);
        }
    }
}
