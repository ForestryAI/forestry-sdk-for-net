using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// A stem's identification, StanForD's (spec 003, FR-002): <c>Id</c> = "{MachineKey}_{StemKey}"
    /// (<see cref="Identification.Create"/>); its operational contract number and machine user id as dimensions; its
    /// object, species group and operator keys must refer to definitions earlier in the document
    /// </summary>
    internal sealed class StemIdentificationPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine key, no machine user id, no object key, or a reference
        /// to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Stem stem = telemetry.Telemetry.AsType<Stem>();
            string what = $"Stem {stem.StemKey}";
            string machineKey = StanForDContext.MachineKey(telemetry, context, what);
            string machineUserId = StanForDContext.MachineUserID(telemetry, context, what);

            StanForDContext.RequireDefinition<ObjectDefinition>(telemetry, context, what, nameof(Stem.ObjectKey), stem.ObjectKey, definition => definition.ObjectKey);
            StanForDContext.RequireDefinition<SpeciesGroupDefinition>(telemetry, context, what, nameof(Stem.SpeciesGroupKey), stem.SpeciesGroupKey, definition => definition.SpeciesGroupKey);
            StanForDContext.RequireDefinition<OperatorDefinition>(telemetry, context, what, nameof(Stem.OperatorKey), stem.OperatorKey, definition => definition.OperatorKey);

            string contract = HarvestingContext.Contract(telemetry, context, what);
            telemetry.Set(nameof(Stem.OperationalContractNumber), contract);
            telemetry.Set(nameof(Stem.MachineUserID), machineUserId);
            telemetry.Set(nameof(Stem.Id), Identification.Create(machineKey, stem.StemKey));

            next(telemetry);
        }
    }

    /// <summary>
    /// A log's identification, StanForD's (spec 003, FR-002): <c>Id</c> = "{MachineKey}_{StemKey}_{LogKey}"
    /// (<see cref="Identification.Create"/>); its stem's key, contract and machine user id as dimensions; its product
    /// key must refer to a definition earlier in the document
    /// </summary>
    internal sealed class LogIdentificationPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine key, no machine user id, no enclosing stem, no object key
        /// on the stem, or a reference to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Log log = telemetry.Telemetry.AsType<Log>();
            ContextTelemetry stemTelemetry = HarvestingContext.StemTelemetry(telemetry, context);
            Stem stem = stemTelemetry.Telemetry.AsType<Stem>();
            string what = $"Log {log.LogKey} of Stem {stem.StemKey}";
            string machineKey = StanForDContext.MachineKey(telemetry, context, what);
            string machineUserId = StanForDContext.MachineUserID(telemetry, context, what);

            StanForDContext.RequireDefinition<ProductDefinition>(telemetry, context, what, nameof(Log.ProductKey), log.ProductKey, definition => definition.ProductKey);

            string contract = HarvestingContext.Contract(stemTelemetry, context, what);
            telemetry.Set(nameof(Log.OperationalContractNumber), contract);
            telemetry.Set(nameof(Log.MachineUserID), machineUserId);
            telemetry.Set(nameof(Log.StemKey), stem.StemKey);
            telemetry.Set(nameof(Log.Id), Identification.Create(machineKey, stem.StemKey, log.LogKey));

            next(telemetry);
        }
    }
}
