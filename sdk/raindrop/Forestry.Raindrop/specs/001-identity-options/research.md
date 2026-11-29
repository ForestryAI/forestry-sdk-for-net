# Research: Identity options, alphabets, README and tests

Decisions for spec 001 (#159). Each: decision, rationale, alternatives. Findings from reading the code
(2026-11-29) are marked **Found**.

## R1 - The public surface

- **Decision**:
  - `public sealed class IdentityOptions`: settable properties `Prefix`, `Alphabet`, `Length`,
    `Lifetime`, `CreationRate`, `Nodes`, `Separator`, `Epoch`; `IsReadOnly`; locked by the first
    factory created from it (R7).
  - `public enum IdentityAlphabet { Crockford, Full, Digits, Letters }` (`Crockford` is 0, the default).
  - `public sealed class IdentityFactory`: `IdentityFactory(IdentityOptions options, int nodeId,
    TimeProvider? timeProvider = null)`, `Identity NewIdentity()`, `Options`, `NodeId`.
  - `public readonly struct Identity : IEquatable<Identity>, IComparable<Identity>`: `ToString()`,
    `static Identity Parse(string text, IdentityOptions options)`, `static bool TryParse(string? text,
    IdentityOptions options, out Identity identity)`, `int GetNode(IdentityOptions options)`, equality
    and comparison operators.
  - Removed: `Profile`, `Profile.Create`, `Identity.NewIdentity(profile[, nodeId])`,
    `Identity(string)`, `Identity.Alphabet`, `MaxPrefixLength`, `MaxSuffixLength`, `ToString("d"|"s")`.
- **Rationale**: Spec FR-001 to FR-019, FR-023; the names the developer used (`IdentityOptions`,
  `IdentityFactory`). Options as a plain class mirror the SDK's other options (`DeserializeXmlOptions`)
  and bind from configuration (FR-005). Reading needs the options (FR-015), so parsing takes them.
- **Alternatives considered**: keeping `Profile` as the options (rejected by the developer: choices and
  layout mixed); a static `Raindrop.Create(options)` factory (hides the factory's state again); an
  `IIdentityFactory` interface (nothing to swap yet).

## R2 - Alphabets and how many bits a suffix holds

- **Decision**: An internal codec per alphabet: its characters in sort order, its base *b*, and the bits
  a suffix of *n* characters holds: `floor(log2(b^n))`, at most 128. Maximum suffix lengths within 128
  bits:

  | Alphabet | Characters | Base | Bits per character | Longest suffix |
  |---|---|---|---|---|
  | `Crockford` | `0-9`, `A-Z` without I, L, O, U | 32 | 5 | 25 (125 bits) |
  | `Full` | `0-9`, `A-Z` | 36 | about 5.17 | 24 (124 bits) |
  | `Digits` | `0-9` | 10 | about 3.32 | 38 (126 bits) |
  | `Letters` | `A-Z` | 26 | about 4.70 | 27 (126 bits) |

  Each alphabet's characters are in ASCII order, so text compares like the value (R4).
- **Rationale**: FR-011, FR-012. The usable bits are the whole bits that fit, so every value below
  `2^bits` has a text and the arithmetic in refusal messages (R9) is exact.
- **Alternatives considered**: today's fixed 21-character maximum (it came from 5-bit shifts only);
  using all of `b^n` values instead of whole bits (packing time, node and counter into a mixed radix is
  harder to explain and to read back).

## R3 - Writing and reading a suffix

- **Decision**: The packed value is written **most significant character first**, padded to the
  suffix's length with the alphabet's first character. `Crockford` keeps a shift path (5 bits per
  character, no division); the others divide and multiply by their base on `UInt128`. Reading checks
  each character against the alphabet: lower case is upper-cased for all; for `Crockford`, I and L read
  as 1 and O as 0, and U fails (clarification 2); a value at or above `2^bits` fails.
  **Found**: today's suffix is written **least significant character first** (`UnpackSuffix` puts bits
  0-4 in the first character), so text order is not time order; this changes.
- **Rationale**: FR-013 (text sorts like creation), FR-016, SC-005 (Crockford no slower than today).
- **Alternatives considered**: `BigInteger` (allocates); one division path for every alphabet (slower
  for Crockford, the default).

## R4 - The packed value's layout

- **Decision**: From the most significant bit: **time** (units since the epoch) | **node** |
  **counter** | **random filler**. The counter restarts at 0 in each new time unit. Seconds are used
  when the layout fits in seconds, else milliseconds (as today).
  **Found**: today the order is time | node | random | counter, so identities made in the same second
  on one node sort by their random bits, not by creation.
- **Rationale**: C1 and SC-001: on one node, value and text sort by creation, including within one time
  unit. Filler last keeps identities from one unit differing in more than the counter without breaking
  the order.
- **Alternatives considered**: today's order (breaks C1 within a unit); no filler (identities would be
  dense and guessable; the README states that filler is not a secret, only spread).

## R5 - Time: epoch, lifetime and the clock

- **Decision**: `Epoch` is a `DateTimeOffset`, default `2026-01-01T00:00:00Z` (clarification 1);
  `Lifetime` a `TimeSpan`. Time is `(now - Epoch)` in the layout's unit. The clock is
  `System.TimeProvider` (`TimeProvider.System` by default), passed to the factory; tests use their
  own `TimeProvider` subclass. A factory refuses (`InvalidOperationException`) when `now` is before
  the epoch, and when `now` is past `Epoch + Lifetime`, both when it is created (FR-003) and when an
  identity is requested (FR-008).
  **Found**: today time is Unix seconds or milliseconds masked to the timestamp's bits, so it wraps at
  once for any lifetime shorter than the time since 1970 (the tests' 17 years included), and an event is
  written on every wrap.
- **Rationale**: FR-007, FR-008, S0. `TimeProvider` is in the base library (A1), and is how .NET
  replaces clocks in tests.
- **Alternatives considered**: keeping the internal `IClock` (cannot be replaced from outside);
  wrapping with an event (duplicates possible, S0); `Microsoft.Extensions.TimeProvider.Testing` in the
  tests (a new package for one small class).

## R6 - Creation rate, waiting and the clock going backwards

- **Decision**: `CreationRate` is identities **per second** per node, whatever the unit; in milliseconds
  the counter holds `ceil(rate / 1000)` per millisecond. The factory keeps the last unit and counter in
  one `long` updated by compare-and-swap (as today). The unit used is `max(now, last)`, so a clock
  going backwards never reuses an earlier unit; when the counter is full in that unit, the factory
  waits (`SpinWait`) for the next one and writes the existing creation-rate overflow event.
- **Rationale**: FR-009, FR-010, S0. A per-second rate is what a developer can reason about; spec FR-001
  is worded "per second" to match (G0).
- **Alternatives considered**: a rate per unit (the unit is chosen by Raindrop, so the developer could
  not know what they asked for); borrowing future units when the clock goes back (identities would sort
  after ones not yet made).

## R7 - Locking the options

- **Decision**: Every setter throws `InvalidOperationException` once `IsReadOnly` is true. The first
  `IdentityFactory` created from the options validates them, computes the internal layout (R8), and
  locks them; later factories reuse that layout. Validation collects every problem into one message.
- **Rationale**: FR-002, FR-003, FR-004; the SDK's own options lock the same way. Locking also means a
  reader always knows the prefix and separator (clarification 4).
- **Alternatives considered**: an immutable record (configuration binding needs setters); validating in
  each setter (the arithmetic needs all values together).

## R8 - The internal layout and its arithmetic

- **Decision**: `internal sealed class IdentityLayout` computed from locked options: prefix characters,
  separator characters, suffix characters (`Length - prefix - separator`), suffix bits (R2), unit
  (seconds or milliseconds), time bits (`ceil(log2(lifetime in units + 1))`), node bits
  (`ceil(log2(nodes))`), counter bits (R6), filler bits (the rest). Options are refused when the
  suffix has no characters left, or when time + node + counter bits exceed the suffix bits in both
  units.
- **Rationale**: FR-003, FR-003a, FR-012.
- **Alternatives considered**: keeping the fields public (FR-004).

## R9 - Refusal messages

- **Decision**: Messages in `Messages.cs`, formatted with values, in the order of FR-003a: prefix and
  separator first, then the suffix's characters and bits in the alphabet, then the bits needed for
  lifetime, creation rate and nodes, then the shortest suffix and identity that would hold them, e.g.
  "The prefix 'FOR' is 3 characters plus the separator '-', so 4 of the identity's 8 characters are
  the suffix. 4 Crockford characters hold 20 bits; a lifetime of 17 years, a creation rate of 32 per
  second and 64 nodes need 40 bits. The shortest suffix holding them is 8 characters (an identity of
  12)." Text that cannot be read names the character and its position.
- **Rationale**: FR-003a, SC-004; the developer: "documentation and exception text is important".
- **Alternatives considered**: error codes (a library, not a service).

## R10 - Prefix and separator

- **Decision**: `Prefix` is 0 to 5 characters `0-9`, `A-Z` (lower case upper-cased at lock), stored
  packed as today (6 bits per character). `Separator` is a `char?`, default `'-'`; `null` means none.
  A separator that is a character of the prefix's or the alphabet's characters is refused (it could not
  be found again). Text is `prefix + separator + suffix`; the separator is written (and counted in `Length`)
  only when there is a prefix, so an identity never starts with it.
- **Rationale**: Clarification 4; FR-014, FR-015.
- **Alternatives considered**: prefixes in the suffix's alphabet (declined by the developer).

## R11 - Identity as a value

- **Decision**: `Identity` holds the packed prefix (`uint`), the suffix value (`UInt128`), the prefix
  and suffix lengths, the alphabet and the separator; equality and comparison use the prefix, suffix,
  lengths and alphabet (not the separator, which is formatting). `ToString()` builds its text with
  `string.Create` into the one string allocation. Comparison orders by prefix, then suffix value.
  **Found**: today's `ToString(char)` allocates three arrays before the string.
- **Rationale**: FR-018, FR-019, C4.
- **Alternatives considered**: storing the text (allocates on creation and doubles the size).

## R12 - Node ids

- **Decision**: An `int` node id, `0 <= nodeId < Nodes`, checked by the factory's constructor; one
  node (`Nodes = 1`) has no node bits. Resolving a node id from a host stays an example in the tests
  (Service Fabric through `IOptionsMonitor`), with a Kubernetes note in the README (the pod ordinal of a
  StatefulSet).
- **Rationale**: FR-006, FR-017.
- **Alternatives considered**: `byte` (limits nodes to 256 without reason).

## R13 - Configuration binding

- **Decision**: Tests bind `IdentityOptions` from in-memory configuration (`Prefix`, `Alphabet` by name,
  `Length`, `Lifetime` as `"17.00:00:00"`-style text, `Separator`) and through named `IOptionsMonitor`
  options, so two kinds of identity live side by side. Adds `Microsoft.Extensions.Configuration.Binder`, `Microsoft.Extensions.Options.ConfigurationExtensions` (for
  `Configure<T>(name, section)`, US4)
  (and its in-memory source) to the **tests only**, through the central package versions.
- **Rationale**: FR-005, A1 (the package itself references nothing).
- **Alternatives considered**: no configuration test (FR-005 untested).

## R14 - Tests, split by area into partial files

- **Decision** (developer, 2026-11-29): the tests are one `public partial class IdentityTests`, split by
  area into files named `Identity.<area>.Tests.cs` (developer, at the US1 shells: the `.Tests` makes them
  easy to see as one class's files), replacing today's single `IdentityTests.cs`:
  - `Identity.Options.Tests.cs`: settings, locking, refusals and their messages (US1, FR-001 to FR-005).
  - `Identity.Factory.Tests.cs`: node ids, uniqueness, waiting, the clock going backwards, the lifetime's
    end, threads (US1, FR-006 to FR-010).
  - `Identity.Alphabets.Tests.cs`: each alphabet's characters, bits, longest suffix, time order (US2, US3,
    FR-011 to FR-013).
  - `Identity.Text.Tests.cs`: writing and reading, with and without prefix and separator, forgiving
    Crockford, refused text (FR-014 to FR-017).
  - `Identity.Values.Tests.cs`: equality, comparison, hashing (FR-018, FR-019).
  - `Identity.Services.Tests.cs`: configuration binding, named options, the Service Fabric example (FR-005,
    R12).
  - `Identity.Performance.Tests.cs`: allocations and time per identity (FR-022, C4), trait
    `Category=Performance`.
  - `Identity.Readme.Tests.cs`: the README's examples, so the README cannot drift from the code (US4,
    SC-006; added with the tasks).
  - `Fixtures/ManualTimeProvider.cs`: a `TimeProvider` the tests move by hand.
  `Forestry.Raindrop.Tests.runsettings` leaves performance tests out; `Performance.runsettings` runs
  only them (as the other silos).
- **Rationale**: FR-021, FR-022, C5, A3.
- **Alternatives considered**: one file (today's 750 lines); a class per area (shared helpers repeated).

## R15 - Performance baseline

- **Decision**: Before changing code, measure today's Crockford identities (create, `ToString`, parse,
  compare) with the same performance tests against `Profile` and record the numbers here; afterwards
  the new code must be no slower (SC-005). Raindrop is added to CI's performance matrix.
- **Baseline** (T002, 2026-11-29, the developer's Windows 11 machine, .NET 10.0.7, Release, 1,000,000
  each after 10,000 warm-up; `Profile.Create("FOR", 12, 17 years, 2^20 per second, 64 nodes)`, node 5;
  the rate is high so a million identities do not wait out real seconds):

  | Operation | Time per call | Allocated per call |
  |---|---|---|
  | `Identity.NewIdentity(profile, 5)` | 999 ns | 104 bytes |
  | `ToString("d")` | 277 ns | 192 bytes |
  | `new Identity(string)` | 164 ns | 0 bytes |
  | `Equals` | 8.6 ns | 0 bytes |
  | `GetHashCode` | 25.5 ns | 0 bytes |

  Today's `NewIdentity` builds the suffix as a string and parses it back, hence its allocation; the
  reworked factory packs the value directly.
- **After US1** (2026-11-29, same machine): create 131 ns and 0 bytes, `ToString` 112-145 ns and one
  string, parse 30 ns, `Equals` 7.5-8.5 ns, `GetHashCode` 13 ns, comparing and hashing allocating
  nothing.
- **How "no slower" is checked**: the performance tests assert allocations exactly (C4) and print the
  times; times (the fastest of three runs) are asserted against this table times 1.1 on the developer's
  machine at each story's performance gate; in Debug and in CI they are printed, not asserted (the baseline is a Release
  measurement, found at eng spec 002's local gate), since eng spec 001
  (FR-007, R6.7) lets CI's performance gate fail only on what noisy runners cannot distort (corrected
  2026-11-29, eng spec 002's constitution check: the first version asserted times 2 in CI).
- **Rationale**: SC-005 needs a "today" that is written down.
- **Alternatives considered**: BenchmarkDotNet (a new dependency; the other silos use test-based gates).

## R16 - Documentation

- **Decision**: `README.md` rewritten per FR-020 (what an identity is made of; options; the alphabets
  table of R2; why Crockford: fewer bits to save space, then no characters to mistake, and the reading
  forgiveness; the prefix's history and how prefix and separator take their characters first; node ids;
  two factories with one node id; #155's masked contract numbers); an `ARCHITECTURE.md` summarizing
  R2-R8; `CHANGELOG.md` with the breaking changes under 1.0.0-beta.3; XML docs on every public member
  (D0).
- **Rationale**: FR-020, D0, US4.
- **Alternatives considered**: README only (the layout's reasons would live only here).
