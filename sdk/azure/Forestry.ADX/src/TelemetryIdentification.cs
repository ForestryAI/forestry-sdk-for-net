using Forestry.Serialization;

namespace Forestry.ADX
{
    /// <summary>
    /// Says which manifest a telemetry belongs to, by what key, and how to tell a reused key from a copy (ADX spec 003,
    /// research R11). Set through <see cref="UploadOptions.CreateIdentification"/>, one instance per upload
    /// </summary>
    /// <remarks>
    /// <para>
    /// An upload configured with an identification stores only telemetries whose key is new to their manifest,
    /// <c>manifest/{Name}/{scope}.json</c> in the container; copies are counted in <see cref="UploadResult.Copies"/>.
    /// </para>
    /// <para>The terms, as this package uses them:</para>
    /// <list type="bullet">
    /// <item><b>Identification</b>: this class, the rule for every telemetry of an upload, e.g. <c>forestry-ai</c>.</item>
    /// <item><b>Identity</b>: what the rule gives one telemetry, a <see cref="TelemetryIdentity"/>: scope, key, fingerprint.</item>
    /// <item><b>Scope</b>: which manifest holds the key, e.g. a machine user id and a contract.</item>
    /// <item><b>Key</b>: what is unique within the scope, e.g. a stem key. A key in the manifest was stored before.</item>
    /// <item><b>Fingerprint</b>: values that never differ between copies; a listed key with another fingerprint is a
    /// <see cref="UploadOptions.FingerprintMismatch"/>, a likely wipe of the machine's computer.</item>
    /// <item><b>Identified telemetry and followers</b>: the telemetry the key belongs to, e.g. a stem, and those that
    /// follow it, e.g. its logs. The first of them to come decides for all; the key is recorded when the identified
    /// telemetry completes.</item>
    /// <item><b>Copy</b>: a telemetry whose key, and fingerprint, are listed already: not stored, counted in
    /// <see cref="UploadResult.Copies"/>.</item>
    /// <item><b>Invalid identity</b>: a telemetry without one, or a follower whose identified telemetry never comes: see
    /// <see cref="UploadOptions.InvalidIdentity"/>.</item>
    /// </list>
    /// <para>
    /// Not to be confused with a telemetry's <c>Id</c> column, which an interpretation such as Forestry.StanForD.Harvesting's
    /// <c>MetricIdentification</c> sets for queries. A bridge such as Forestry.ADX.StanForD sets both from one choice.
    /// </para>
    /// </remarks>
    public abstract class TelemetryIdentification
    {
        /// <summary>
        /// The manifest folder under <c>manifest/</c>: lower-case letters <c>a-z</c>, digits <c>0-9</c> and <c>-</c>, e.g.
        /// <c>forestry-ai</c>. Two identifications with one name share manifests, so give each its own
        /// </summary>
        public abstract string Name { get; }

        /// <summary>
        /// The telemetry's identity: its scope, key and fingerprint, and whether it is identified or follows; null when it
        /// has none, an invalid identity, handled by <see cref="UploadOptions.InvalidIdentity"/>
        /// </summary>
        /// <remarks>
        /// Return null, do not throw, when:
        /// <list type="bullet">
        /// <item>the telemetry's type has no rule here, though the blob definition stores it: the identification and the
        /// blob definition disagree;</item>
        /// <item>a value the scope or the key needs is missing or empty, e.g. a stem without its machine key.</item>
        /// </list>
        /// Never build an identity from an empty value: <see cref="TelemetryIdentity"/> throws
        /// <see cref="ArgumentException"/> for an empty scope part or key, which fails the upload whatever
        /// <see cref="UploadOptions.InvalidIdentity"/> says.
        /// </remarks>
        /// <param name="telemetry">A telemetry the blob definition gives a partition; the others never come here</param>
        public abstract TelemetryIdentity? Identify(Telemetry telemetry);
    }

    /// <summary>
    /// Where a telemetry is kept in the manifests: its scope (the manifest), its key, and its fingerprint (ADX spec 003,
    /// research R11). Scope and key are compared as written (FR-009)
    /// </summary>
    public sealed class TelemetryIdentity
    {
        private TelemetryIdentity(IReadOnlyList<string> scope, string key, string? fingerprint, bool isFollower)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentException.ThrowIfNullOrEmpty(key);

            if (scope.Count == 0)
            {
                throw new ArgumentException("A scope has at least one part.", nameof(scope));
            }

            foreach (string part in scope)
            {
                if (string.IsNullOrEmpty(part))
                {
                    throw new ArgumentException("A scope's parts are not empty.", nameof(scope));
                }
            }

            Scope = [.. scope];
            Key = key;
            Fingerprint = fingerprint;
            IsFollower = isFollower;
        }

        /// <summary>
        /// A telemetry kept in the manifest, e.g. a stem: recorded under its key when it completes
        /// </summary>
        /// <param name="scope">The manifest's parts, e.g. a contract and a machine user id; none empty</param>
        /// <param name="key">Its key within the scope, e.g. a stem key; not empty</param>
        /// <param name="fingerprint">What tells it from another telemetry under the same key, e.g. after the machine's
        /// computer was wiped; null when the identification has none</param>
        /// <exception cref="ArgumentException">The scope has no part, a part or the key is empty</exception>
        /// <exception cref="ArgumentNullException">The scope or key is null</exception>
        public static TelemetryIdentity Identified(IReadOnlyList<string> scope, string key, string? fingerprint = null) =>
            new(scope, key, fingerprint, isFollower: false);

        /// <summary>
        /// A telemetry belonging to an identified telemetry, e.g. a log of a stem: stored or left out with it. Its
        /// fingerprint is the one its identified telemetry would give, read only when it is the first of its key (the
        /// butt log) and so decides (R2, R11)
        /// </summary>
        /// <param name="scope">Its identified telemetry's scope</param>
        /// <param name="key">Its identified telemetry's key</param>
        /// <param name="fingerprint">Its identified telemetry's fingerprint, or null</param>
        /// <exception cref="ArgumentException">The scope has no part, a part or the key is empty</exception>
        /// <exception cref="ArgumentNullException">The scope or key is null</exception>
        public static TelemetryIdentity Follows(IReadOnlyList<string> scope, string key, string? fingerprint = null) =>
            new(scope, key, fingerprint, isFollower: true);

        /// <summary>
        /// The manifest's parts, as written
        /// </summary>
        public IReadOnlyList<string> Scope { get; }

        /// <summary>
        /// The key within the scope, as written
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// What tells it from another telemetry under the same key; null when the identification has none
        /// </summary>
        public string? Fingerprint { get; }

        /// <summary>
        /// Whether it belongs to an identified telemetry (<see cref="Follows"/>) rather than being kept itself
        /// </summary>
        public bool IsFollower { get; }
    }

    /// <summary>
    /// What an upload does with an invalid identity (<see cref="UploadOptions.InvalidIdentity"/>, research R10) or with a
    /// likely wipe (<see cref="UploadOptions.FingerprintMismatch"/>, R14)
    /// </summary>
    public enum IdentityReaction
    {
        /// <summary>
        /// The upload ends with an <see cref="InvalidDataException"/>, nothing committed
        /// </summary>
        Fail,

        /// <summary>
        /// The telemetry is left out and counted in <see cref="UploadResult.Ignored"/>
        /// </summary>
        Ignore,

        /// <summary>
        /// The telemetry is stored, and its key or fingerprint set in the manifest
        /// </summary>
        Set
    }
}
