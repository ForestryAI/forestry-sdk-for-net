# Forestry Raindrop

Structured identities that are unique without asking anything outside the process: no database
sequence, no coordination service, no lock across machines. Inspired by Twitter's
[Snowflake](https://github.com/twitter-archive/snowflake): each identity packs **when** it was made,
**which node** made it and **how many** that node had made in that moment, so identities from many
nodes never collide and sort by when they were made. Snowflakes are all alike; raindrops differ
depending on when and where they hit.

Free under the MIT license, with no dependencies beyond .NET.

## First identities

```csharp
IdentityOptions options = new()
{
    Prefix = "FOR",
    Length = 12,      // FOR, '-' and 8 characters
    Nodes = 64
};

IdentityFactory factory = new(options, nodeId);
Identity identity = factory.NewIdentity();   // e.g. FOR-0K3M8Q2T
```

`IdentityOptions` describe one kind of identity; an `IdentityFactory` generates them on one node.
Create the factory once and keep it: it remembers the last identity it made.

## What an identity is made of

An identity is a **prefix** naming its kind, a **separator**, and a **suffix**:

```text
FOR - 0058R050
│   │ └─ suffix: 8 Crockford characters, 40 bits
│   └─── separator
└─────── prefix
```

The suffix's bits, most significant first:

| Part | Bits here | Holds |
|---|---|---|
| time | 29 | seconds since the epoch (here 86,400: one day after it) |
| node | 6 | the node that made it (here 5, of 64) |
| counter | 5 | how many that node made in that second before it (here 0, of 32) |
| filler | 0 | random bits, when the suffix has bits to spare |

Because time comes first and the suffix is written most significant character first, identities
sort by when they were made, both as values and as text: the next one on node 5 that second is
`FOR-0058R051`, and the first on node 6 is `FOR-0058R060`.

## Choosing options

| Setting | Default | What it decides |
|---|---|---|
| `Prefix` | none | 0 to 5 digits or letters A-Z naming the kind of identity |
| `Separator` | `-` | the character after the prefix (written only with a prefix); `null` for none |
| `Alphabet` | `Crockford` | the suffix's characters (see [Alphabets](#alphabets)) |
| `Length` | 12 | the whole identity: prefix, separator and suffix |
| `Lifetime` | 17 years | how long after the epoch identities can be made |
| `CreationRate` | 32 | identities per second and node |
| `Nodes` | 1 | how many nodes make them at once |
| `Epoch` | 2026-01-01 UTC | when the lifetime starts |

The options can be changed until a factory (or `Identity.Parse`) uses them; then they are locked, since
identities depend on them not changing. That is when they are checked.

**The prefix and separator come first.** `Length` is the whole identity, so the prefix and
separator take their characters out of it before the suffix gets the rest. The suffix must hold the
bits the lifetime, creation rate and nodes need; if it cannot, the options are refused with the
arithmetic spelled out:

```csharp
IdentityOptions options = new() { Prefix = "FOR", Length = 8, Nodes = 64 };
```

`new IdentityFactory(options)` throws an `InvalidOperationException`:

> The identity options cannot be used: Length 8: the prefix 'FOR' is 3 characters plus the
> separator '-', so 4 of the identity's 8 characters are the suffix. 4 Crockford characters hold 20
> bits; a lifetime of 17 years, a creation rate of 32 per second and 64 nodes need 40 bits. The
> shortest suffix holding them is 8 characters (an identity of 12).

What each part needs: the lifetime in seconds (17 years: 29 bits), the nodes (64: 6 bits) and the
creation rate (32: 5 bits). A longer lifetime, more nodes or a higher rate need more characters; a
shorter lifetime fewer. When seconds do not fit, Raindrop counts milliseconds instead, if those fit.

## Alphabets

| `Alphabet` | Characters | Bits per character | Longest suffix | Choose it for |
|---|---|---|---|---|
| `Crockford` (default) | `0-9`, `A-Z` without I, L, O, U | 5 | 25 (125 bits) | identities people read, type or copy, stored compactly |
| `Full` | `0-9`, `A-Z` | about 5.17 | 24 (124 bits) | the fewest characters, when no person reads them |
| `Digits` | `0-9` | about 3.32 | 38 (126 bits) | identities that must look like a number, e.g. contract numbers |
| `Letters` | `A-Z` | about 4.70 | 27 (126 bits) | codes that must not look like numbers |

Each alphabet's characters are in ASCII order, so text sorts like the value in every alphabet.

### Why Crockford is the default

[Crockford's base 32](https://www.crockford.com/base32.html) is why Raindrop was built the way it is:

- **Space.** 32 characters are exactly 5 bits, so a suffix packs without waste and is read and
  written by shifting bits, the fastest path. It is what Raindrop was first built to save.
- **People.** It leaves out I, L and O, which are easily mistaken for 1 and 0, and U, so an
  identity never spells an obscene word by accident.
- **Forgiving reading.** Since people copy identities by hand, Raindrop reads `I` and `L` as `1`
  and `O` as `0` in Crockford identities, and lower case in every alphabet. `U` is refused, with
  its position: it looks like no digit, and Crockford keeps it as a check symbol.

## Time: the epoch and the lifetime

Identities count time from the options' `Epoch` (2026-01-01 UTC unless set) for their `Lifetime`.
Past the lifetime's end a factory refuses to make more, rather than start over and repeat earlier
identities; a clock before the epoch is refused too. The message says when the lifetime ended and to
set a later epoch.

**Short identities need a recent epoch.** 8 digits hold 26 bits: at 1,000 per second, that is 12
hours. So such identities set their epoch to just before they are made (see
[Masked contract numbers](#masked-contract-numbers)).

When the creation rate is reached within one second, the factory waits for the next one. When the
clock goes backwards (a virtual machine's clock corrected, say), the factory keeps counting in the
last second it used, so nothing repeats and nothing sorts earlier.

## Nodes

Every running factory for one kind of identity needs its own node id, from 0 to `Nodes - 1`. Two
factories with the same options and the same node id can make the same identity: that is the one
thing Raindrop cannot detect for you. Within one process, create one factory per kind of identity
and share it; it is safe to use from several threads at once.

Where the node id comes from is the host's:

- **Service Fabric**: from the node's name, through `IOptionsMonitor` (see
  [the tests' example](test/Fixtures/ServiceFabric.Node.cs)).
- **Kubernetes**: a StatefulSet's pod name ends with its ordinal (`raindrop-0`, `raindrop-1`, …),
  stable across restarts; read it from the `HOSTNAME` environment variable.

## Reading identities back

```csharp
Identity identity = Identity.Parse(text, options);
int node = identity.GetNode(options);         // 5

bool read = Identity.TryParse("FOR-0K3M8Q2U", options, out _);   // false: U is not a Crockford character
```

Text is read with the options it was made with, since they say the prefix, separator, alphabet and
length. A `FormatException` names what is wrong: the character and its position, the length
expected, or the prefix or separator missing.

Identities are values: equal when prefix, suffix and alphabet are equal, ordered by prefix then
suffix. Creating one allocates nothing, writing its text allocates only the string, and comparing and
hashing allocate nothing.

## Configuration

`IdentityOptions` is a plain class, so configuration binds it, and named options keep several kinds
of identity side by side:

```json
{
  "Identities": {
    "Stems": { "Prefix": "STM", "Length": 12, "Nodes": 4 },
    "Contracts": { "Alphabet": "Digits", "Separator": "", "Length": 8, "Lifetime": "12:00:00", "CreationRate": 1000, "Epoch": "2026-11-29T00:00:00Z" }
  }
}
```

```csharp
services.Configure<IdentityOptions>("Stems", configuration.GetSection("Identities:Stems"));
services.Configure<IdentityOptions>("Contracts", configuration.GetSection("Identities:Contracts"));

using ServiceProvider provider = services.BuildServiceProvider();
IOptionsMonitor<IdentityOptions> identities = provider.GetRequiredService<IOptionsMonitor<IdentityOptions>>();

IdentityFactory stems = new(identities.Get("Stems"), nodeId: 2);
IdentityFactory contracts = new(identities.Get("Contracts"));
```

(The contracts' epoch is set just before a run, as in [Masked contract numbers](#masked-contract-numbers).)
Raindrop itself references no configuration package; `Configure<T>(name, section)` comes from
Microsoft.Extensions.Options.ConfigurationExtensions in your application.

## Masked contract numbers

The SDK's StanForD samples replace every real contract number with one Raindrop makes (#155): 8
digits, so they still look like contract numbers, the same masked number for every document of a
contract.

```csharp
IdentityOptions contracts = new()
{
    Alphabet = IdentityAlphabet.Digits,
    Separator = null,
    Length = 8,
    Epoch = DateTimeOffset.UtcNow.AddHours(-1),   // 8 digits hold 12 hours at 1,000 per second
    Lifetime = TimeSpan.FromHours(12),
    CreationRate = 1000
};

IdentityFactory factory = new(contracts);
string masked = factory.NewIdentity().ToString();   // e.g. 40719352
```

## Diagnostics

A factory waiting because its creation rate was reached writes a warning to the event source
`Identity.CreationRateOverflowEventName` ("IdentityCreationRateOverflow"), with the node id, and
counts it in the event counter `creation-rate-overflow`. Frequent waits mean the creation rate is
set too low for the load.

## History

The prefix is a remainder of Raindrop's first use, with Biometria (Sweden's timber measurement
association), where a short prefix named the kind of identity; it keeps its rule of up to 5 digits or
letters. The time, node and counter come from Snowflake, the alphabet from Crockford.

## Dependencies

- **.NET 10** (`net10.0`), the only target framework.
- **No other packages.** `TimeProvider`, `UInt128` and the random filler come with .NET.

## Status

Spec 001 (#159): options and factories, four alphabets, time from an epoch, this README. Next: the
first release on nuget.org (#161). The design is in [ARCHITECTURE.md](ARCHITECTURE.md).

## Tests

```bash
dotnet test Forestry.Raindrop.slnx
dotnet test test/Forestry.Raindrop.Tests.csproj -s test/Performance.runsettings
```

The README's examples are tests ([Identity.Readme.Tests.cs](test/Identity.Readme.Tests.cs)), so
they cannot drift from the code. Performance tests (trait `Category=Performance`) are left out of a
plain `dotnet test`.
