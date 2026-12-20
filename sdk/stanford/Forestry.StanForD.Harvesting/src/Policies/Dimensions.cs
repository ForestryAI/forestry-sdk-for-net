using Forestry.Serialization;
using Forestry.Serialization.Policies;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// Copies dimensions onto a stem or log (FR-021 to FR-023): everything a query filters or groups on
    /// is on the telemetry itself, so no query joins
    /// </summary>
    internal static class Dimensions
    {
        /// <summary>
        /// The kept common definition of type <typeparamref name="TDefinition"/> with <paramref name="value"/>
        /// as its key
        /// </summary>
        /// <exception cref="InvalidDataException">No such definition is kept (FR-003)</exception>
        public static TDefinition Definition<TDefinition>(DeserializeContext context, Func<TDefinition, bool> matches, string what, string keyMember, int value)
            where TDefinition : Telemetry =>
            context.Telemetries<TDefinition>()
                .Where(telemetry => !telemetry.IsOpen)
                .Select(telemetry => telemetry.Telemetry.AsType<TDefinition>())
                .FirstOrDefault(matches)
                ?? throw new InvalidDataException($"{what} refers to {keyMember} {value}, but no {typeof(TDefinition).Name} before it has that key.");

        /// <summary>
        /// Sets a stem's dimensions on <paramref name="target"/>: the stem itself, or one of its logs
        /// </summary>
        /// <param name="stemTelemetry">The stem, as a context telemetry</param>
        /// <param name="target">The telemetry to set: the stem or a log inside it</param>
        /// <param name="context"></param>
        /// <param name="what">The target, as named in an error, e.g. "Log 1 of Stem 619254"</param>
        public static void FromStem(ContextTelemetry stemTelemetry, ContextTelemetry target, DeserializeContext context, string what)
        {
            Stem stem = stemTelemetry.Telemetry.AsType<Stem>();
            bool isLog = !ReferenceEquals(stemTelemetry, target);

            if (isLog)
            {
                CopyIfSet(stemTelemetry, target, nameof(Stem.StemNumber), stem.StemNumber);

                // Set before its stem completes: StanForD writes the DBH before the logs (ADX spec 003, R2)
                CopyIfSet(stemTelemetry, target, nameof(Stem.DBH), stem.DBH);
                CopyIfSet(stemTelemetry, target, nameof(Stem.ObjectKey), stem.ObjectKey);
                CopyIfSet(stemTelemetry, target, nameof(Stem.SubObjectKey), stem.SubObjectKey);
                CopyIfSet(stemTelemetry, target, nameof(Stem.SpeciesGroupKey), stem.SpeciesGroupKey);
                CopyIfSet(stemTelemetry, target, nameof(Stem.OperatorKey), stem.OperatorKey);
            }

            if (stemTelemetry.IsSet(nameof(Stem.ObjectKey)))
            {
                ObjectDefinition definition = Definition<ObjectDefinition>(context, d => d.ObjectKey == stem.ObjectKey, what, nameof(Stem.ObjectKey), stem.ObjectKey);
                target.SetText(nameof(Stem.ObjectUserID), definition.ObjectUserID);

                // KNOWN PROBLEM, cause not known yet (README "Known problems", #155): real documents hold stems
                // of sub-objects only their contract's earlier documents define. Until it is understood, such a
                // stem keeps its key and its sub-object's name and user id stay empty, as the industry reads
                // them; an undefined object still fails
                if (stemTelemetry.IsSet(nameof(Stem.SubObjectKey))
                    && context.Telemetries<SubObject>()
                        .Where(telemetry => !telemetry.IsOpen)
                        .Select(telemetry => telemetry.Telemetry.AsType<SubObject>())
                        .FirstOrDefault(s => s.ObjectKey == stem.ObjectKey && s.SubObjectKey == stem.SubObjectKey) is { } subObject)
                {
                    target.SetText(nameof(Stem.SubObjectName), subObject.SubObjectName);
                    target.SetText(nameof(Stem.SubObjectUserID), subObject.SubObjectUserID);
                }
            }

            if (stemTelemetry.IsSet(nameof(Stem.SpeciesGroupKey)))
            {
                SpeciesGroupDefinition definition = Definition<SpeciesGroupDefinition>(context, d => d.SpeciesGroupKey == stem.SpeciesGroupKey, what, nameof(Stem.SpeciesGroupKey), stem.SpeciesGroupKey);
                target.SetText(nameof(Stem.SpeciesGroupName), definition.SpeciesGroupName);
                target.SetText(nameof(Stem.SpeciesGroupInfo), definition.SpeciesGroupInfo);
                target.SetText(nameof(Stem.SpeciesGroupUserID), definition.SpeciesGroupUserID);
                target.SetText(nameof(Stem.SpeciesGroupVersion), definition.SpeciesGroupVersion);
            }

            if (stemTelemetry.IsSet(nameof(Stem.OperatorKey)))
            {
                OperatorDefinition definition = Definition<OperatorDefinition>(context, d => d.OperatorKey == stem.OperatorKey, what, nameof(Stem.OperatorKey), stem.OperatorKey);
                target.SetText(nameof(Stem.OperatorBusinessName), definition.OperatorBusinessName);
                target.SetText(nameof(Stem.OperatorUserID), definition.OperatorUserID);
            }

            if (HarvestingContext.Enclosing<Machine>(stemTelemetry, context) is { } machine)
            {
                Machine value = machine.Telemetry.AsType<Machine>();
                target.SetText(nameof(Stem.LoggingContractorBusinessID), value.LoggingContractorBusinessID);
                target.Set(nameof(Stem.MachineKey), value.MachineKey);
                target.SetText(nameof(Stem.MachineOwnerID), value.MachineOwnerID);
            }
        }

        /// <summary>
        /// Sets a text, empty when the document has none. An empty element, e.g. <c>&lt;MachineOwnerID&gt;&lt;/MachineOwnerID&gt;</c>,
        /// is read as <c>null</c>, as StanForD means it; a metric's text is never <c>null</c> (spec 004, R53)
        /// </summary>
        /// <param name="telemetry">The stem or log</param>
        /// <param name="member">The text member to set</param>
        /// <param name="value">The text, as written, or <c>null</c></param>
        public static void SetText(this ContextTelemetry telemetry, string member, string? value) =>
            telemetry.Set(member, value ?? string.Empty);

        private static void CopyIfSet(ContextTelemetry from, ContextTelemetry to, string member, int value)
        {
            if (from.IsSet(member))
            {
                to.Set(member, value);
            }
        }
    }
}
