# Public API: Forestry.Raindrop after spec 001

Namespace `Forestry.Raindrop`. Breaking changes are allowed: the package is unreleased (1.0.0-beta).
Reasons in [research](../research.md).

## Added

```csharp
public enum IdentityAlphabet
{
    Crockford = 0,   // 0-9, A-Z without I, L, O, U; the default
    Full,            // 0-9, A-Z
    Digits,          // 0-9
    Letters          // A-Z
}

public sealed class IdentityOptions
{
    public string Prefix { get; set; }              // ""
    public char? Separator { get; set; }            // '-'; null for none
    public IdentityAlphabet Alphabet { get; set; }  // Crockford
    public int Length { get; set; }                 // 12: the whole identity
    public TimeSpan Lifetime { get; set; }          // 17 years
    public int CreationRate { get; set; }           // 32 per second per node
    public int Nodes { get; set; }                  // 1
    public DateTimeOffset Epoch { get; set; }       // 2026-01-01T00:00:00Z
    public bool IsReadOnly { get; }
}

public sealed class IdentityFactory
{
    public IdentityFactory(IdentityOptions options, int nodeId = 0, TimeProvider? timeProvider = null);

    public IdentityOptions Options { get; }
    public int NodeId { get; }

    public Identity NewIdentity();
}

public readonly struct Identity : IEquatable<Identity>, IComparable<Identity>
{
    public const string CreationRateOverflowEventName = "IdentityCreationRateOverflow";   // kept: the event a waiting factory writes

    public static Identity Parse(string text, IdentityOptions options);
    public static bool TryParse(string? text, IdentityOptions options, out Identity identity);

    public int GetNode(IdentityOptions options);

    public override string ToString();              // prefix, separator, suffix

    public bool Equals(Identity other);
    public int CompareTo(Identity other);
    public static bool operator ==(Identity left, Identity right);
    public static bool operator !=(Identity left, Identity right);
    public static bool operator <(Identity left, Identity right);
    public static bool operator >(Identity left, Identity right);
    public static bool operator <=(Identity left, Identity right);
    public static bool operator >=(Identity left, Identity right);
}
```

## Exceptions

| When | Exception | Message says |
|---|---|---|
| Options do not fit, or a setting is out of range, at the first factory | `InvalidOperationException` | every problem; size in FR-003a's order (prefix and separator first) |
| A setter on locked options | `InvalidOperationException` | the options are locked and by what |
| A node id outside `0..Nodes-1` | `ArgumentOutOfRangeException` | the id and the range |
| The clock before the epoch, or past the lifetime | `InvalidOperationException` | the epoch, the lifetime's end, and to set a later epoch |
| Text that cannot be read | `FormatException` | the character and its position, or the length expected |

## Removed

`Profile` and `Profile.Create`; `Identity.NewIdentity(Profile)` and `Identity.NewIdentity(Profile,
byte)`; `Identity(string)`; `Identity.Alphabet`; `Identity.MaxPrefixLength`,
`Identity.MaxSuffixLength`; `Identity.ToString(string)` (`"d"`, `"s"`: the separator is now an option).
