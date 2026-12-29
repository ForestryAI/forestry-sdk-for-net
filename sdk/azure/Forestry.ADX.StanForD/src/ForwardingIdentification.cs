using System.Globalization;
using Forestry.Serialization;
using Forestry.StanForD;
using Forestry.StanForD.Forwarding;

namespace Forestry.ADX.StanForD
{
    /// <summary>
    /// Whose interpretation decides which partial loads and object ends are duplicates when uploading: which members
    /// identify them (StanForD spec 005; ADX spec 005). Set with <see cref="ForwardingUpload.UseIdentification"/>;
    /// <see cref="ForestryAI"/> unless another is chosen
    /// </summary>
    /// <remarks>
    /// A forwarder repeats its earlier loads in later documents, so most partial loads read are copies. Partial loads and
    /// object ends are each identified by themselves and share a manifest, apart from Harvesting's.
    /// </remarks>
    public sealed class ForwardingIdentification
    {
        /// <summary>
        /// Between the parts of a key in a manifest. Changing it would make every stored key unknown
        /// </summary>
        private const char Delimiter = '_';

        private readonly TelemetryIdentification _identification;

        private ForwardingIdentification(TelemetryIdentification identification)
        {
            _identification = identification;
        }

        /// <summary>
        /// <c>forestry-ai-forwarding</c>: a partial load is its <c>OperationalContractNumber</c>, <c>MachineUserID</c>,
        /// <c>LoadKey</c> and <c>PartialLoadKey</c>, kept per contract and machine user id, with the fingerprint
        /// <c>ObjectKey:LocationKey:DeliveryKey:UnloadingTime</c>. An object end is its contract number, machine user id,
        /// <c>ObjectKey</c> and <c>EndDate</c>: ended again at another time, it is stored again
        /// </summary>
        public static ForwardingIdentification ForestryAI { get; } = new(new ForestryAIUpload());

        /// <summary>
        /// <c>stanford-forwarding</c>: only the keys StanForD's documentation names. A partial load is its
        /// <c>MachineKey</c>, <c>LoadKey</c> and <c>PartialLoadKey</c>, and an object end its <c>MachineKey</c> and
        /// <c>ObjectKey</c>, kept per machine, without a fingerprint
        /// </summary>
        /// <remarks>
        /// Some machines give every object the same key. The end of such a machine's next object is then taken for a copy
        /// and not stored, and nothing says so; <see cref="ForestryAI"/> stores it
        /// </remarks>
        public static ForwardingIdentification StanForD { get; } = new(new StanForDUpload());

        /// <summary>
        /// The name, and the manifests' folder: <c>manifest/{Name}/</c>
        /// </summary>
        public string Name => _identification.Name;

        /// <summary>
        /// What an upload compares: a partial load's or object end's scope, key and fingerprint. It keeps nothing between
        /// telemetries, so one instance serves every upload
        /// </summary>
        public TelemetryIdentification CreateIdentification() => _identification;

        private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// In UTC, so the same moment written with another offset is the same text (R5)
        /// </summary>
        private static string Text(DateTimeOffset value) => value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

        private static string PartialLoadKey(PartialLoad load) => string.Join(Delimiter, Text(load.LoadKey), Text(load.PartialLoadKey));

        /// <summary>
        /// Starts with a word, so it never equals a partial load's key, which is digits (R4)
        /// </summary>
        private static string ObjectEndKey(ObjectEnd end) => string.Join(Delimiter, "end", Text(end.ObjectKey));

        private sealed class ForestryAIUpload : TelemetryIdentification
        {
            public override string Name => "forestry-ai-forwarding";

            /// <remarks>
            /// An object end's date is in its key, not a fingerprint: another fingerprint is reported as a likely wipe, and
            /// an object ended again is not one (R4)
            /// </remarks>
            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                PartialLoad { OperationalContractNumber.Length: > 0, MachineUserID.Length: > 0 } load => TelemetryIdentity.Identified(
                    [load.OperationalContractNumber, load.MachineUserID], PartialLoadKey(load), Fingerprint(load)),
                ObjectEnd { OperationalContractNumber.Length: > 0, MachineUserID.Length: > 0 } end => TelemetryIdentity.Identified(
                    [end.OperationalContractNumber, end.MachineUserID], string.Join(Delimiter, ObjectEndKey(end), Text(end.EndDate))),
                _ => null
            };

            private static string Fingerprint(PartialLoad load) =>
                string.Join(':', Text(load.ObjectKey), Text(load.LocationKey), Text(load.DeliveryKey), Text(load.UnloadingTime));
        }

        /// <summary>
        /// One manifest per machine, not split as Harvesting's: some machines use dates as load keys, so a block of keys
        /// would hold one load (R6)
        /// </summary>
        private sealed class StanForDUpload : TelemetryIdentification
        {
            public override string Name => "stanford-forwarding";

            public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
            {
                PartialLoad { MachineKey.Length: > 0 } load => TelemetryIdentity.Identified([load.MachineKey], PartialLoadKey(load)),
                ObjectEnd { MachineKey.Length: > 0 } end => TelemetryIdentity.Identified([end.MachineKey], ObjectEndKey(end)),
                _ => null
            };
        }
    }
}
