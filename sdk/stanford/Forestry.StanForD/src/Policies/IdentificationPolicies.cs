using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Policies {
    /// <summary>
    /// The machine never comes out: it stays open around every stem, where the policies find it as an
    /// ancestor
    /// </summary>
    internal sealed class MachinePolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            telemetry.Enumerate(false);
            next(telemetry);
        }
    }

    /// <summary>
    /// A stem's identification (FR-001, #155): its operational contract number and machine user id, and
    /// <c>Id</c> = "{operational contract number}-{machine user id}-{stem key}", never global
    /// (<see cref="Identification"/>); its object, species group and operator keys must refer to definitions
    /// earlier in the document (FR-003)
    /// </summary>
    internal sealed class StemIdentificationPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine user id, no object key, an object without a contract
        /// number, or a reference to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Stem stem = telemetry.Telemetry.AsType<Stem>();
            string what = $"Stem {stem.StemKey}";
            string machineUserId = Harvesting.MachineUserID(telemetry, context, what);

            Harvesting.RequireDefinition<ObjectDefinition>(telemetry, context, what, nameof(Stem.ObjectKey), stem.ObjectKey, definition => definition.ObjectKey);
            Harvesting.RequireDefinition<SpeciesGroupDefinition>(telemetry, context, what, nameof(Stem.SpeciesGroupKey), stem.SpeciesGroupKey, definition => definition.SpeciesGroupKey);
            Harvesting.RequireDefinition<OperatorDefinition>(telemetry, context, what, nameof(Stem.OperatorKey), stem.OperatorKey, definition => definition.OperatorKey);

            string contract = Harvesting.Contract(telemetry, context, what);
            telemetry.Set(nameof(Stem.OperationalContractNumber), contract);
            telemetry.Set(nameof(Stem.MachineUserID), machineUserId);
            telemetry.Set(nameof(Stem.Id), Identification.Format(contract, machineUserId, stem.StemKey));

            next(telemetry);
        }
    }

    /// <summary>
    /// A log's identification (FR-002, #155): its stem's key, contract and machine user id, and <c>Id</c> =
    /// "{operational contract number}-{machine user id}-{stem key}-{log key}", never global
    /// (<see cref="Identification"/>); its product key must refer to a definition earlier in the document
    /// (FR-003)
    /// </summary>
    internal sealed class LogIdentificationPolicy : EnumerationPolicy
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidDataException">No machine user id, no enclosing stem, no object key on the
        /// stem, an object without a contract number, or a reference to an undefined definition</exception>
        public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
        {
            Log log = telemetry.Telemetry.AsType<Log>();
            ContextTelemetry stemTelemetry = Harvesting.StemTelemetry(telemetry, context);
            Stem stem = stemTelemetry.Telemetry.AsType<Stem>();
            string what = $"Log {log.LogKey} of Stem {stem.StemKey}";
            string machineUserId = Harvesting.MachineUserID(telemetry, context, what);

            Harvesting.RequireDefinition<ProductDefinition>(telemetry, context, what, nameof(Log.ProductKey), log.ProductKey, definition => definition.ProductKey);

            string contract = Harvesting.Contract(stemTelemetry, context, what);
            telemetry.Set(nameof(Log.OperationalContractNumber), contract);
            telemetry.Set(nameof(Log.MachineUserID), machineUserId);
            telemetry.Set(nameof(Log.StemKey), stem.StemKey);
            telemetry.Set(nameof(Log.Id), Identification.Format(contract, machineUserId, stem.StemKey, log.LogKey));

            next(telemetry);
        }
    }
}
