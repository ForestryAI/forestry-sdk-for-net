# Contract: public API of Forestry.StanForD and Forestry.StanForD.Harvesting

Signatures only; names are proposals (R24-R31). Doc comments say the same as the READMEs (D0, FR-008).

## Forestry.StanForD (namespace `Forestry.StanForD`)

```csharp
public abstract class Metric : Telemetry
{
    public required string Id { get; set; }
}

public static class Identification
{
    public const char Delimiter = '_';
    public static string Create(string machineReference, params ReadOnlySpan<int> keys);   // ArgumentException when empty
}

public enum PolicyReaction { Fail, Warn, Ignore }

public sealed class StanForDOptions
{
    public PolicyReaction MachineKeyNotGuid { get; set; } = PolicyReaction.Fail;
    public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;
}

public static class StanForDOptionsExtensions
{
    // The machine, the common definitions and their parts, their policies, the enum converter factory
    public static DeserializeXmlOptions AddStanForD(this DeserializeXmlOptions options, Action<StanForDOptions>? configure = null);
}

public static class StanForDContext   // lookups for message packages' policies
{
    public static Machine Machine(ContextTelemetry telemetry, DeserializeContext context, string what);
    public static string MachineKey(ContextTelemetry telemetry, DeserializeContext context, string what);      // fails when missing or empty
    public static string MachineUserID(ContextTelemetry telemetry, DeserializeContext context, string what);   // fails when missing, as today
    public static ObjectDefinition Object(ContextTelemetry telemetry, int objectKey, DeserializeContext context, string what);
    public static void RequireDefinition<TDefinition>(ContextTelemetry telemetry, DeserializeContext context, string what,
        string keyMember, int value, Func<TDefinition, int> key) where TDefinition : Telemetry;
}

public sealed class Machine : Telemetry            // + MachineKey, MachineOwnerID
public sealed class ObjectDefinition : Telemetry   // - Id (and the other three definitions)
```

Unchanged and public: `StanForDCategoryAttribute`, the definition parts. Made public, since the moved Harvesting code
uses them (R24): `Converters.StanForDEnumConverter<TEnum>` and `StanForDCategoryAttribute.Members<TTelemetry>(string element)`.

## Forestry.StanForD.Harvesting (namespace `Forestry.StanForD.Harvesting`)

```csharp
public sealed class Stem : Metric                  // + MachineKey, MachineOwnerID
public sealed class Log : Metric                   // + MachineKey, MachineOwnerID
public sealed class HarvestedProductionHeader : Telemetry

public enum UnmatchedOccurrence { Fail, Ignore }

public sealed class HarvestingOptions
{
    public UnmatchedOccurrence Unmatched { get; set; } = UnmatchedOccurrence.Fail;
    public PolicyReaction MachineKeyNotGuid { get; set; } = PolicyReaction.Ignore;
    public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;
}

public static class HarvestingOptionsExtensions
{
    public static DeserializeXmlOptions AddHarvesting(this DeserializeXmlOptions options, Action<HarvestingOptions>? configure = null);
    public static TOptions AddHarvesting<TOptions>(this TOptions options) where TOptions : SerializeOptions;
}

// CuttingReason, ProcessingCategory, CoordinateReferenceSystem and the stem and log parts move here too
```

## Client use

```csharp
using Forestry.StanForD.Harvesting;

DeserializeXmlOptions options = new DeserializeXmlOptions()
    .AddHarvesting(harvesting => harvesting.MachineKeyNotGuid = PolicyReaction.Warn);
```

## Breaking changes (nothing is released, 1.0.0-beta)

| Change | Who is affected |
|---|---|
| `Stem`, `Log`, `AddHarvesting`, `HarvestingOptions` move to another package and namespace | Forestry.ADX.StanForD, samples |
| `Id`'s value changes | stored blobs (deleted), `UniqueStems()`/`UniqueLogs()` (now by named columns) |
| `Identification.Format` overloads replaced by `Create` | none outside the package |
| definitions lose `Id` | none (checked, R27) |
