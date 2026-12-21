using System.Globalization;
using Forestry.Serialization;
using Forestry.StanForD;
using Forestry.StanForD.Harvesting;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// One choice for both sides of Harvesting's identity (ADX spec 003, research R12, R15): the metrics' <c>Id</c>, built
    /// while reading, and the upload's identification, which decides what is a copy. Set with
    /// <see cref="HarvestingUpload.UseIdentification"/>; <see cref="ForestryAI"/> unless another is chosen
    /// </summary>
    /// <remarks>
    /// <para>
    /// The <c>Id</c> and the manifest agree: a stem's scope and key are its <c>Id</c>'s parts, so a stem an upload takes
    /// for new has an <c>Id</c> no stem stored with the same identification has.
    /// </para>
    /// <para>
    /// A stem is the identified telemetry; its logs follow it, read before it. Only <see cref="ForestryAI"/> has a
    /// fingerprint, so only it can tell a reused key, a likely wipe, from a copy (R14): with the other two a reused key
    /// is taken for a copy.
    /// </para>
    /// </remarks>
    public sealed class HarvestingIdentification
    {
        private readonly TelemetryIdentification _identification;

        private HarvestingIdentification(string name, MetricIdentification metricIdentification, TelemetryIdentification identification)
        {
            Name = name;
            MetricIdentification = metricIdentification;
            _identification = identification;
        }

        /// <summary>
        /// <c>forestry-ai</c>: a stem is <c>{MachineUserID}_{OperationalContractNumber}_{StemKey}</c>, kept per contract
        /// and machine user id, with the fingerprint <c>StemNumber:DBH:ButtLogLength</c>
        /// </summary>
        public static HarvestingIdentification ForestryAI { get; } = new("forestry-ai", new ForestryAIMetrics(), new ForestryAIUpload());

        /// <summary>
        /// <c>papinet</c>: a stem is <c>{MachineKey}_{ObjectKey}_{StemKey}</c>, kept per machine and object, without a
        /// fingerprint
        /// </summary>
        public static HarvestingIdentification PapiNet { get; } = new("papinet", new PapiNetMetrics(), new PapiNetUpload());

        /// <summary>
        /// <c>stanford</c>: a stem is <c>{MachineKey}_{StemKey}</c>, kept per machine and block of 100,000 stem keys (so
        /// one manifest holds at most 100,000 keys, R8), without a fingerprint
        /// </summary>
        public static HarvestingIdentification StanForD { get; } = new("stanford", MetricIdentification.StanForD, new StanForDUpload());

        /// <summary>
        /// The name, and the manifests' folder: <c>manifest/{Name}/</c>
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The reading's side: how <c>Stem.Id</c> and <c>Log.Id</c> are built
        /// </summary>
        public MetricIdentification MetricIdentification { get; }

        /// <summary>
        /// The upload's side: a stem's scope, key and fingerprint; a log follows its stem. It keeps nothing between
        /// telemetries, so one instance serves every upload
        /// </summary>
        public TelemetryIdentification CreateIdentification() => _identification;

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Forestry AI's <c>Id</c>, joined with <see cref="Identification.Delimiter"/>: not with
        /// <see cref="Identification.Create(string, ReadOnlySpan{int})"/>, whose keys are numbers and
        /// would lose the contract's leading zero. It reads from the right: the keys and the contract are digits, so a machine user id holding the delimiter is still
        /// unambiguous
        /// </summary>
        private sealed class ForestryAIMetrics : MetricIdentification
        {
            public override string StemId(Stem stem) =>
                string.Join(Identification.Delimiter, stem.MachineUserID, stem.OperationalContractNumber, Text(stem.StemKey));

            public override string LogId(Log log) =>
                string.Join(Identification.Delimiter, log.MachineUserID, log.OperationalContractNumber, Text(log.StemKey), Text(log.LogKey));
        }

        /// <summary>
        /// The butt log comes first and gives its stem's fingerprint: its length is the stem's <c>ButtLogLength</c>
        /// </summary>
        private sealed class ForestryAIUpload : TelemetryIdentification
        {
            public override string Name => "forestry-ai";

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                Stem { OperationalContractNumber.Length: > 0, MachineUserID.Length: > 0 } stem => TelemetryIdentity.Identified(
                    [stem.OperationalContractNumber, stem.MachineUserID], Text(stem.StemKey), Fingerprint(stem.StemNumber, stem.DBH, stem.ButtLogLength)),
                Log { OperationalContractNumber.Length: > 0, MachineUserID.Length: > 0 } log => TelemetryIdentity.Follows(
                    [log.OperationalContractNumber, log.MachineUserID], Text(log.StemKey), Fingerprint(log.StemNumber, log.DBH, log.MachineLength)),
                _ => null
            };

            private static string Fingerprint(int stemNumber, int dbh, int buttLogLength) =>
                string.Create(CultureInfo.InvariantCulture, $"{stemNumber}:{dbh}:{buttLogLength}");
        }

        private sealed class PapiNetMetrics : MetricIdentification
        {
            public override string StemId(Stem stem) => Identification.Create(stem.MachineKey, stem.ObjectKey, stem.StemKey);

            public override string LogId(Log log) => Identification.Create(log.MachineKey, log.ObjectKey, log.StemKey, log.LogKey);
        }

        private sealed class PapiNetUpload : TelemetryIdentification
        {
            public override string Name => "papinet";

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                Stem { MachineKey.Length: > 0 } stem => TelemetryIdentity.Identified([stem.MachineKey, Text(stem.ObjectKey)], Text(stem.StemKey)),
                Log { MachineKey.Length: > 0 } log => TelemetryIdentity.Follows([log.MachineKey, Text(log.ObjectKey)], Text(log.StemKey)),
                _ => null
            };
        }

        private sealed class StanForDUpload : TelemetryIdentification
        {
            /// <summary>
            /// Stem keys per manifest (R8)
            /// </summary>
            private const int Block = 100_000;

            public override string Name => "stanford";

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                Stem { MachineKey.Length: > 0 } stem => TelemetryIdentity.Identified([stem.MachineKey, Text(stem.StemKey / Block)], Text(stem.StemKey)),
                Log { MachineKey.Length: > 0 } log => TelemetryIdentity.Follows([log.MachineKey, Text(log.StemKey / Block)], Text(log.StemKey)),
                _ => null
            };
        }
    }
}
