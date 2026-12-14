# Contract: public API added

Signatures only; documentation comments follow the packages' rules. Everything else in [data-model.md](../data-model.md)
is internal.

## Forestry.ADX

```csharp
namespace Forestry.ADX
{
    /// Says which manifest a telemetry belongs to, by what key, and how to tell a reused key from a copy
    public abstract class TelemetryIdentification
    {
        /// The manifest folder under manifest/: a-z, 0-9 and -
        public abstract string Name { get; }

        /// The telemetry's identity, or null when it cannot be placed (UploadOptions.InvalidIdentity)
        public abstract TelemetryIdentity? Identify(Telemetry telemetry);
    }

    public sealed class TelemetryIdentity
    {
        /// A telemetry kept in the manifest: a stem
        public static TelemetryIdentity Identified(IReadOnlyList<string> scope, string key, string? fingerprint = null);

        /// A telemetry belonging to an identified telemetry: a log. Its fingerprint is the one its stem would give,
        /// read only when it is the first of its key (the butt log) and so decides (R2, R11)
        public static TelemetryIdentity Follows(IReadOnlyList<string> scope, string key, string? fingerprint = null);

        public IReadOnlyList<string> Scope { get; }
        public string Key { get; }
        public string? Fingerprint { get; }
        public bool IsFollower { get; }
    }

    /// What an upload does with a telemetry it cannot place (R10) or a likely wipe (R14): Fail ends the upload,
    /// nothing committed; Ignore leaves the telemetry out; Set stores it and sets its key or fingerprint in the manifest
    public enum IdentityReaction { Fail, Ignore, Set }

    /// Diagnostics (R14): the event source and the event written when a key comes with another fingerprint
    public static class AzureDataExplorerDiagnostics
    {
        public const string EventSourceName = "Forestry-ADX";
        public const string FingerprintMismatchEventName = "FingerprintMismatch";
        public const string FingerprintMismatchCounterName = "fingerprint-mismatch";
    }

    public sealed class UploadOptions
    {
        // added
        public Func<TelemetryIdentification>? CreateIdentification { get; set; }
        public TimeSpan MaxManifestWait { get; set; }          // 30 s
        public long MaxManifestSize { get; set; }              // 16 MiB
        public IdentityReaction InvalidIdentity { get; set; }     // Fail
        public IdentityReaction FingerprintMismatch { get; set; }        // Set
    }

    public sealed class UploadResult
    {
        // renamed: LeftOut → Ignored, now also counting Ignore reactions (R9)
        public IReadOnlyDictionary<Type, long> Ignored { get; }
        // added
        public IReadOnlyDictionary<Type, long> Copies { get; }
        public IReadOnlyList<UploadedManifest> Manifests { get; }
    }

    public sealed class UploadedManifest
    {
        public required string Name { get; init; }
        public long Added { get; init; }
        public bool Saved { get; init; }
    }
}
```

Failures thrown by `UploadAsync`, nothing committed:

| Exception | When |
|---|---|
| `TimeoutException` | a manifest was held by another upload longer than `MaxManifestWait`; names the manifest |
| `InvalidDataException` | a manifest of a newer version, larger than `MaxManifestSize`, or not readable; an invalid identity with `InvalidIdentity = Fail`; a reused key with `FingerprintMismatch = Fail`, naming the manifest and the key |
| `ClientResultException` | a lease or manifest call refused (as for blocks today) |

## Forestry.ADX.StanForD

```csharp
namespace Forestry.ADX.StanForD
{
    /// One choice for the metrics' Id and the upload's identification (R12, R15)
    public sealed class HarvestingIdentification
    {
        public static HarvestingIdentification ForestryAI { get; }   // forestry-ai, the default of AddHarvesting()
        public static HarvestingIdentification PapiNet { get; }      // papinet
        public static HarvestingIdentification StanForD { get; }     // stanford

        public string Name { get; }                                   // the manifest folder
        public MetricIdentification MetricIdentification { get; }    // the reading: Stem.Id, Log.Id
        public TelemetryIdentification CreateIdentification();        // the upload: scope, key, fingerprint
    }

    public static class HarvestingUpload
    {
        // added: sets the deserialization's MetricIdentification and the upload's CreateIdentification together
        public static UploadOptions UseIdentification(this UploadOptions options, HarvestingIdentification identification);
    }
}
```

Usage: `options.AddHarvesting(h => h.UseIdentification(HarvestingIdentification.PapiNet));`

## Forestry.StanForD.Harvesting

```csharp
public sealed class Stem
{
    // added: the butt log's machine length; 0 for a stem without logs
    public int ButtLogLength { get; set; }
}

public sealed class Log
{
    // added: its stem's DBH, so the butt log carries the whole fingerprint (R2)
    public int DBH { get; set; }
}

/// How a stem's and a log's Id are built (R15); StanForD's by default
public abstract class MetricIdentification
{
    public static MetricIdentification StanForD { get; }     // {MachineKey}_{StemKey}, a log adds _{LogKey}
    public abstract string StemId(Stem stem);
    public abstract string LogId(Log log);
}

public sealed class HarvestingOptions
{
    // added
    public MetricIdentification MetricIdentification { get; set; }   // MetricIdentification.StanForD
}
```

## `kusto/Harvesting.kql`

- `Stems` gains `ButtLogLength:int`; `Logs` gains `DBH:int`.
- `UniqueStems()` groups by `Contract, MachineUserID, StemKey, StemNumber, DBH, ButtLogLength`.
