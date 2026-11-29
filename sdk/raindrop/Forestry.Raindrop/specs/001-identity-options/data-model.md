# Data model: Identity options, alphabets, README and tests

See [research](research.md) for the reasons (R-numbers).

## IdentityOptions (public, settable until locked)

| Setting | Type | Default | Rule (checked at lock) |
|---|---|---|---|
| `Prefix` | `string` | `""` | 0-5 characters `0-9`, `A-Z` (lower case upper-cased) (R10) |
| `Separator` | `char?` | `'-'` | none, or a character that is in neither the prefix's nor the alphabet's characters (R10) |
| `Alphabet` | `IdentityAlphabet` | `Crockford` | one of the four (R2) |
| `Length` | `int` | `12` | the whole identity; `Length - prefix - separator` >= 1 and within the alphabet's longest suffix (R2, R8) |
| `Lifetime` | `TimeSpan` | 17 years (`6209.00:00:00`) | > 0 (R5) |
| `CreationRate` | `int` | `32` | >= 1, identities per second per node (R6) |
| `Nodes` | `int` | `1` | >= 1 (R12) |
| `Epoch` | `DateTimeOffset` | `2026-01-01T00:00:00Z` | `Epoch + Lifetime` not already past when a generator is created (R5) |
| `IsReadOnly` | `bool` | `false` | true once a generator has been created from the options (R7) |

Every setter throws `InvalidOperationException` when `IsReadOnly`. A refusal lists every problem, the
size problem in the order of FR-003a (R9).

## IdentityLayout (internal, computed at lock)

| Field | Meaning |
|---|---|
| `PrefixCharacters`, `SeparatorCharacters` | taken first out of `Length`; the separator counts only with a prefix |
| `SuffixCharacters` | `Length - PrefixCharacters - SeparatorCharacters` |
| `SuffixBits` | `floor(log2(base^SuffixCharacters))`, <= 128 |
| `Unit` | seconds, or milliseconds when seconds do not fit |
| `TimeBits` | `ceil(log2(Lifetime in units + 1))` |
| `NodeBits` | `ceil(log2(Nodes))`, 0 for one node |
| `CounterBits` | `ceil(log2(rate per unit))`, rate per unit = `CreationRate` or `ceil(CreationRate / 1000)` |
| `FillerBits` | `SuffixBits - TimeBits - NodeBits - CounterBits`, >= 0 |

Packed suffix value, most significant first: `time | node | counter | filler` (R4).

## IdentityGenerator (public)

| Part | Meaning |
|---|---|
| `Options` | the locked options |
| `NodeId` | `0 <= NodeId < Nodes` |
| clock | a `TimeProvider`, `TimeProvider.System` unless given |
| state | one `long`: last unit since the epoch and counter, updated by compare-and-swap (R6) |

States of a request: **unit known** (`max(now, last)`) → **counter free** (identity packed and written)
or **counter full** (wait for the next unit, event written) → … ; **before the epoch** or **past the
lifetime** → refused.

## Identity (public value type)

| Part | Meaning |
|---|---|
| prefix | packed, 6 bits per character, and its length |
| suffix | the packed value (`UInt128`) and its length in characters |
| alphabet | how the suffix is written |
| separator | how the text joins prefix and suffix (formatting only, not in equality) |

Equal when prefix, suffix, both lengths and alphabet are equal; ordered by prefix, then suffix value
(R11).
