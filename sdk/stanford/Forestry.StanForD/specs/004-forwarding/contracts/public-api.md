# Contract: public API

Signatures only; names are proposals. Members are in [data-model.md](../data-model.md).

## Forestry.StanForD.Forwarding (new, namespace `Forestry.StanForD.Forwarding`)

```csharp
public sealed class PartialLoad : Metric { }
public sealed class ObjectEnd : Metric { }      // reads the EndDate element

public sealed class ForwardingOptions
{
    public UnmatchedOccurrence Unmatched { get; set; } = UnmatchedOccurrence.Fail;
    public PolicyReaction MachineKeyNotGuid { get; set; } = PolicyReaction.Ignore;
    public PolicyReaction ContractNumberMissing { get; set; } = PolicyReaction.Warn;
    public PolicyReaction OperatorMissing { get; set; } = PolicyReaction.Fail;
    public PolicyReaction LoadNumberMissing { get; set; } = PolicyReaction.Fail;
    public PolicyReaction MachineUserIDMissing { get; set; } = PolicyReaction.Fail;
    public MetricIdentification MetricIdentification { get; set; } = MetricIdentification.StanForD;
}

public abstract class MetricIdentification
{
    public static MetricIdentification StanForD { get; }
    public abstract string PartialLoadId(PartialLoad partialLoad);
    public abstract string ObjectEndId(ObjectEnd objectEnd);
}

public static class ForwardingOptionsExtensions
{
    public static DeserializeXmlOptions AddForwarding(this DeserializeXmlOptions options, Action<ForwardingOptions>? configure = null);
    public static TOptions AddForwarding<TOptions>(this TOptions options) where TOptions : SerializeOptions;
}
```

The types that are read but never come out (data-model.md) are public too, as Harvesting's are: the deserializer needs
to create them.

## Forestry.StanForD (changed)

```csharp
public enum UnmatchedOccurrence { Fail, Ignore }          // moved from Harvesting (R43)
public enum CoordinateReferenceSystem { WGS84 }           // moved
public sealed class Latitude : Telemetry                  // moved
{
    public decimal? Value { get; set; }                   // was decimal: null when the element is empty
    public bool TryGetSigned(out decimal degrees);        // new: negative south; false for another category
}
public sealed class Longitude : Telemetry                 // moved
{
    public decimal? Value { get; set; }                   // was decimal
    public bool TryGetSigned(out decimal degrees);        // new: negative west
}

public static class Identification
{
    public static string Create(string machineReference, params ReadOnlySpan<long> keys);   // new overload (R41)
}

public static class StanForDContext
{
    public static void WarnRequiredValueMissing(ContextTelemetry telemetry, DeserializeContext context, string element);   // new
}

public sealed class ObjectDefinition : Telemetry
{
    public DateTimeOffset? StartDate { get; set; }        // new (R40)
}
```

`AddStanForD` called a second time on the same options throws `InvalidOperationException`, saying to use one options
object per message (R44). Today reading fails later, with a message that does not name the cause.

## Breaking changes from 1.0.0-rc.1

| Change | Who is affected | What to do |
|---|---|---|
| Four types move from `Forestry.StanForD.Harvesting` to `Forestry.StanForD` | Code naming one of them, e.g. `harvesting.Unmatched = UnmatchedOccurrence.Ignore` | Add `using Forestry.StanForD;` and rebuild |

No column, value or `Id` of `Stem` or `Log` changes (SC-006).

## Client use

```csharp
using Forestry.StanForD.Forwarding;

DeserializeXmlOptions options = new DeserializeXmlOptions().AddForwarding();

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, options))
{
    switch (telemetry)
    {
        case PartialLoad partialLoad: /* what was put at a landing */ break;
        case ObjectEnd objectEnd: /* this object is finished */ break;
    }
}
```
