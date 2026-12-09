using Forestry.Serialization;
using Forestry.Serialization.Reading;

namespace Forestry.StanForD.Harvesting.Policies {
    /// <summary>
    /// What the Harvesting policies look up in the deserialization context, beyond <see cref="StanForDContext"/>
    /// </summary>
    internal static class HarvestingContext
    {
        /// <summary>
        /// The telemetry open around <paramref name="telemetry"/> of type <typeparamref name="TTelemetry"/>, innermost,
        /// if any
        /// </summary>
        public static ContextTelemetry? Enclosing<TTelemetry>(ContextTelemetry telemetry, DeserializeContext context) where TTelemetry : Telemetry =>
            context.Ancestors(telemetry).FirstOrDefault(ancestor => ancestor.Telemetry is TTelemetry);

        /// <summary>
        /// The operational contract number of the object a stem refers to, a part of its identification
        /// (<see cref="Identification"/>)
        /// </summary>
        /// <param name="stem">The stem, as a context telemetry</param>
        /// <param name="context"></param>
        /// <param name="what">The stem or log, as named in an error</param>
        /// <exception cref="InvalidDataException">No object key, no such object, or an object without a contract
        /// number: the stem cannot be identified (#155)</exception>
        public static string Contract(ContextTelemetry stem, DeserializeContext context, string what)
        {
            ObjectDefinition definition = Object(stem, context, what);

            if (string.IsNullOrEmpty(definition.ContractNumber))
            {
                throw new InvalidDataException($"{what} cannot be identified: {nameof(ObjectDefinition)} {definition.ObjectKey} has no {nameof(ObjectDefinition.ContractNumber)}.");
            }

            return definition.ContractNumber;
        }

        /// <summary>
        /// The <see cref="Stem"/> open around a log
        /// </summary>
        /// <exception cref="InvalidDataException">The log is not inside a stem with a stem key</exception>
        public static Stem Stem(ContextTelemetry log, DeserializeContext context) =>
            StemTelemetry(log, context).Telemetry.AsType<Stem>();

        /// <summary>
        /// The <see cref="Stem"/> open around a log, as a context telemetry (to ask what the document set)
        /// </summary>
        /// <exception cref="InvalidDataException">The log is not inside a stem with a stem key</exception>
        public static ContextTelemetry StemTelemetry(ContextTelemetry log, DeserializeContext context)
        {
            ContextTelemetry? stem = context.Ancestors(log).FirstOrDefault(ancestor => ancestor.Telemetry is Stem);

            if (stem is null || !stem.IsSet(nameof(Harvesting.Stem.StemKey)))
            {
                throw new InvalidDataException($"Log {log.Telemetry.AsType<Log>().LogKey} is not inside a Stem with a {nameof(Harvesting.Stem.StemKey)}.");
            }

            return stem;
        }

        /// <summary>
        /// When the machine created the document, in UTC, from the kept header (FR-007)
        /// </summary>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Stem 619254"</param>
        /// <exception cref="InvalidDataException">No header creation date is read before the telemetry (FR-006)</exception>
        public static DateTimeOffset HarvestingCreationTime(DeserializeContext context, string what)
        {
            ContextTelemetry? header = context.Telemetries<HarvestedProductionHeader>().FirstOrDefault();

            if (header is null || !header.IsSet(nameof(HarvestedProductionHeader.CreationDate)))
            {
                throw new InvalidDataException($"{what} has no creation time: no {nameof(HarvestedProductionHeader)}/{nameof(HarvestedProductionHeader.CreationDate)} is read before it.");
            }

            return header.Telemetry.AsType<HarvestedProductionHeader>().CreationDate.ToUniversalTime();
        }

        /// <summary>
        /// The kept <see cref="ObjectDefinition"/> a stem refers to (FR-009)
        /// </summary>
        /// <param name="stem">The stem, as a context telemetry</param>
        /// <param name="context"></param>
        /// <param name="what">The telemetry, as named in an error, e.g. "Log 1 of Stem 619254"</param>
        /// <exception cref="InvalidDataException">The stem has no object key, or no such object is kept</exception>
        public static ObjectDefinition Object(ContextTelemetry stem, DeserializeContext context, string what)
        {
            if (!stem.IsSet(nameof(Harvesting.Stem.ObjectKey)))
            {
                throw new InvalidDataException($"{what} has no contract: its stem has no {nameof(Harvesting.Stem.ObjectKey)}.");
            }

            return StanForDContext.Object(stem, stem.Telemetry.AsType<Stem>().ObjectKey, context, what);
        }
    }
}
