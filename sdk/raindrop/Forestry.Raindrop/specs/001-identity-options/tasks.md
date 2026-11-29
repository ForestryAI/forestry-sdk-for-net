---

description: "Task list for identity options, alphabets, README and tests (Raindrop spec 001)"
---

# Tasks: Identity options, alphabets, README and tests

**Input**: Design documents from `specs/001-identity-options/` (plan.md, spec.md, research.md R1-R16,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 1.0.1.

**Prerequisites**: research items R1-R16 confirmed by the developer (C6), and today's performance
recorded (R15) before any source changes.

**Board**: feature #159; story issues #162 (US1), #163 (US2), #164 (US3), #165 (US4), each with its
review gate; the release afterwards is #161 (depends on #160).

**Tests**: Required (constitution C5). In every story phase: test shells first, one per acceptance
scenario, quickstart row or edge case; then a **test review gate** (the developer reviews the shells
before any code); then implementation. A story's shells may not compile until its implementation
declares the surface they call (accepted in the other silos).

- **Where tests live** (R14, developer): one `public partial class IdentityTests` in
  `test/`, split by area into `Identity.Options.Tests.cs`, `Identity.Factory.Tests.cs`, `Identity.Alphabets.Tests.cs`,
  `Identity.Text.Tests.cs`, `Identity.Values.Tests.cs`, `Identity.Services.Tests.cs` and `Identity.Performance.Tests.cs`;
  shared helpers in `test/Fixtures/`. Each file adds tests for the story at hand; the file a task
  names is where its tests go.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A3).
- **Time in tests**: `Fixtures/ManualTimeProvider.cs`; no test waits on the real clock except the
  #155 case's "within one second" (SC-003).
- **Performance gate at the end of every story**: `dotnet test test/Forestry.Raindrop.Tests.csproj -s
  test/Performance.runsettings`.
- **Every commit builds** except between a story's shells and its implementation.

**Organization**: Phases by user story in priority order: US1, US2 (P1), then US3, US4 (P2). US2 and US3
each need US1 (options, factory, the Crockford codec); US4 needs US1-US3 (it documents them).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US4)
- Paths are relative to `sdk/raindrop/Forestry.Raindrop/` unless they start at the repository root
  (`.github/`, `eng/`)

## Not in this slice

- Crockford's check symbol; identities longer than 128 bits; storing or registering identities.
- Publishing to nuget.org (#160) and Raindrop's release (#161).

---

## Phase 0: Confirmation and setup

- [x] T001 Developer confirms R1-R16 and the data model's defaults (length 12, separator `-`, 17 years, 32 per second, 1 node, epoch 2026-01-01 UTC) (C6); any change goes into research.md, data-model.md and the contract first (2026-11-29: confirmed with no changes)
- [x] T002 Baseline performance (R15) against today's API, before any source change: a temporary `test/Baseline.Performance.cs` (trait `Category=Performance`) measuring, for `Profile.Create("FOR", 12, 17 years, 2^20, 64)` (a high rate, so a million identities do not wait out real seconds), time and allocated bytes per `Identity.NewIdentity`, `ToString`, `new Identity(string)`, `Equals` and `GetHashCode` (10,000 warm-up, 1,000,000 measured, `GC.GetAllocatedBytesForCurrentThread`); record the numbers in research.md R15 with the date and machine; delete the file in T020 (2026-11-29: done, `test/Baseline.Performance.cs`; create 999 ns and 104 bytes, `ToString` 277 ns and 192 bytes, parse 164 ns, `Equals` 8.6 ns, `GetHashCode` 25.5 ns; recorded in R15)
- [x] T003 [P] Run settings: `test/Forestry.Raindrop.Tests.runsettings` (`Category!=Performance`) and `test/Performance.runsettings` (`Category=Performance`), copied from `../../serialization/Forestry.Serialization/test/`, and `<RunSettingsFilePath>$(MSBuildThisFileDirectory)Forestry.Raindrop.Tests.runsettings</RunSettingsFilePath>` in `test/Forestry.Raindrop.Tests.csproj` (2026-11-29: done)
- [x] T004 [P] Configuration test packages (R13): `Microsoft.Extensions.Configuration.Binder` and `Microsoft.Extensions.Configuration` (in-memory source) at the `10.0.14` line in `eng/packaging/Directory.Packages.props`; `PackageReference`s in `test/Forestry.Raindrop.Tests.csproj` (2026-11-29: done)
- [x] T005 [P] Raindrop in CI's performance matrix in `.github/workflows/ci.yml` (`package: Forestry.Raindrop`, its test folder and project), as the other entries (2026-11-29: done)
- [x] T006 [P] Move `test/FakeOptionsFactory.cs` and `test/ServiceFabric.Node.cs` into `test/Fixtures/` (namespaces unchanged) (2026-11-29: done)
- [x] T007 [P] `test/Fixtures/ManualTimeProvider.cs`: a `TimeProvider` with `GetUtcNow()` returning a settable `DateTimeOffset`, `Advance(TimeSpan)`, `SetUtcNow(DateTimeOffset)` and an optional `AutoAdvance` (a `TimeSpan` added on every read, so long runs move time without a driver), thread-safe (`Interlocked` on ticks) (2026-11-29: done)

---

## Phase 1: User Story 1 - Choose options and generate identities (Priority: P1) 🎯 MVP (#162)

**Goal**: `IdentityOptions` locked by the first `IdentityFactory`; Crockford identities written most
significant first; time from the epoch; refusals explaining the arithmetic (R1, R3-R12).

**Independent Test**: Crockford options and a factory per node generate unique, time-ordered identities
of the right length that read back equal; options that do not fit are refused (quickstart 1-5, 8-11).

### Test shells for User Story 1 ⚠️

- [x] T008 [P] [US1] Defaults and settings in `test/Identity.Options.Tests.cs`: `new IdentityOptions()` has `Prefix ""`, `Separator '-'`, `Alphabet Crockford`, `Length 12`, `Lifetime 6209 days`, `CreationRate 32`, `Nodes 1`, `Epoch 2026-01-01T00:00:00Z`, `IsReadOnly false` (data model) (2026-11-29: `Options_ByDefault_…`)
- [x] T009 [P] [US1] Locking in `test/Identity.Options.Tests.cs` (US1-3, FR-002): after `new IdentityFactory(options)`, `IsReadOnly` is true and every setter throws `InvalidOperationException` saying the options are locked; a second factory from the same options works (2026-11-29: also a second factory from locked options)
- [x] T010 [P] [US1] Refused options in `test/Identity.Options.Tests.cs` (US1-2, FR-003, FR-003a, SC-004, quickstart 2): `Prefix "FOR"`, `Separator '-'`, `Length 8`, 17 years, 32 per second, 64 nodes → `InvalidOperationException` whose message contains, in order, "prefix 'FOR' is 3 characters plus the separator '-'", "4 of the identity's 8 characters", "20 bits", "40", "8 characters (an identity of 12)"; and a theory over: prefix of 6 characters, prefix with `_`, `Length` filled by prefix and separator (no suffix left), `Lifetime` zero, `CreationRate` 0, `Nodes` 0, a separator that is a Crockford character (`'A'`), a suffix longer than 25 Crockford characters; each message names the setting (2026-11-29: the theory covers prefix too long and with `_`, length 4 (no suffix left) and 30 (a 26-character suffix), lifetime, rate and nodes zero, separator `A`; plus a test that a length filled by prefix and separator says no character is left)
- [x] T011 [P] [US1] Epoch in `test/Identity.Options.Tests.cs` and `test/Identity.Factory.Tests.cs` (clarification 1, FR-003, FR-008, US1-7, quickstart 5): a clock past `Epoch + Lifetime` when the factory is created → refused, the message naming the epoch, the lifetime's end and "set a later epoch"; a clock before the epoch → refused; a factory whose clock passes the lifetime's end later refuses `NewIdentity` the same way, never wrapping (2026-11-29: at lock in `Identity.Options.Tests.cs` (12-hour lifetime, clock two days on; a clock before the epoch), past the end in `Identity.Factory.Tests.cs`)
- [x] T012 [P] [US1] Factory and nodes in `test/Identity.Factory.Tests.cs` (US1-1, US1-6, FR-006, quickstart 1): `FOR`, `-`, 12, 17 years, 32, 64 nodes, node 5 → text `FOR-` + 8 Crockford characters; `identity.GetNode(options)` is 5; node -1 and 64 → `ArgumentOutOfRangeException` naming the id and the range (2026-11-29: done)
- [x] T013 [P] [US1] Creation rate and clock in `test/Identity.Factory.Tests.cs` (US1-4, US1-5, FR-009, S0, quickstart 4): with a `ManualTimeProvider` and rate 4: the 5th identity in one second waits until the clock moves (a task completing only after `Advance`), and the creation-rate overflow event is written; clock moved back 10 seconds → the next identities are not repeats and sort after the earlier ones (2026-11-29: `CreationRateOverflowListener` in `Fixtures/IdentityFixtures.cs` counts the event, which keeps its public name `Identity.CreationRateOverflowEventName`)
- [x] T014 [P] [US1] Uniqueness and order in `test/Identity.Factory.Tests.cs` (C0, C1, FR-010, SC-001 for Crockford, quickstart 9): options `Prefix ""`, `Length 12`, 17 years, `CreationRate 1000`, `Nodes 4`; 4 factories (nodes 0-3), 8 threads (2 per factory), 1,000,000 identities, one `ManualTimeProvider` with `AutoAdvance` of 1 ms: no duplicate (a `HashSet<Identity>`); per node, the identities in creation order are sorted both by `CompareTo` and by `string.CompareOrdinal` of their text (2026-11-29: `AssertUniqueAndOrdered(alphabet, length)` for T035 and T041 to reuse; order checked per thread, since two threads share a factory)
- [x] T015 [P] [US1] Text in `test/Identity.Text.Tests.cs` (FR-014-FR-017, clarification 2, quickstart 8): round trip of Crockford identities with prefix and separator, with prefix and no separator, with neither; surrounding whitespace ignored; lower case read; `i`, `I`, `l`, `L` read as `1` and `o`, `O` as `0` (equal to the identity written with `1` and `0`); `U` and `u` → `FormatException` naming the character and its position; a wrong length → `FormatException` naming the expected length; a wrong prefix → `FormatException`; `TryParse` returns false for each without throwing (2026-11-29: positions are 1-based in the whole text; parsing with unlocked options locks them, as a factory does)
- [x] T016 [P] [US1] Values in `test/Identity.Values.Tests.cs` (FR-018, FR-019, R11): equal identities are `==` and have equal hashes; identities differing in prefix, suffix or alphabet are not equal; `CompareTo` and `<`, `>` order by prefix then suffix; `default(Identity)` compares and hashes without throwing; equality does not depend on the separator (2026-11-29: the alphabet's part of inequality moved to T040, since only US3 brings a second alphabet that reads `FOR-00000001`)
- [x] T017 [P] [US1] Services in `test/Identity.Services.Tests.cs` (FR-005, R12, R13, quickstart 10): `IdentityOptions` bound from in-memory configuration (`Prefix`, `Alphabet` as `"Digits"`, `Length`, `Lifetime` as `"1.00:00:00"`, `CreationRate`, `Nodes`, `Separator`, `Epoch`); two named options (`"Contracts"`, `"Stems"`) through `IOptionsMonitor<IdentityOptions>` giving two factories; the node id resolved through `FakeOptionsFactory` and `IOptionsMonitor<NodeId>` as today's Service Fabric example (2026-11-29: binding asserts every setting, `Alphabet` `Digits` bound only, not used, until US2)
- [x] T018 [P] [US1] Performance in `test/Identity.Performance.Tests.cs` (C4, FR-022, SC-005, quickstart 11), trait `Category=Performance`: for the T002 options rebuilt as `IdentityOptions` (`FOR`, `-`, `Length` 16, 17 years, 2^20, 64), time and allocated bytes per `NewIdentity`, `ToString`, `Parse`, `Equals`, `GetHashCode`, `CompareTo`; `NewIdentity` allocates 0 bytes, `ToString` only its string, the others 0; times printed and asserted against R15's table times 1.1 locally and times 2 in CI (R15) (2026-11-29: the trait on each method, since a trait on a partial applies to the whole class; the class takes `ITestOutputHelper` for the times)
- [x] T019 [US1] Delete `test/IdentityTests.cs` (its scenarios are covered by T008-T018 or removed with `Profile`) (2026-11-29: deleted; the shells compile against a stub of the contract, checked and removed)

### Review gate

- [x] T020 [US1] **Test review gate**: the developer reviews T008-T019 on the board (#162) and closes the review before T021 (C5); then delete `test/Baseline.Performance.cs` (T002) (developer, 2026-11-29: passed, with the test files renamed `Identity.<area>.Tests.cs`; `Baseline.Performance.cs` deleted)

### Implementation for User Story 1

- [x] T021 [P] [US1] `IdentityAlphabet` in `src/IdentityAlphabet.cs` (R1, R2): `Crockford = 0`, `Full`, `Digits`, `Letters`, each with an XML doc stating its characters and when to choose it (2026-11-29: done)
- [x] T022 [P] [US1] Internal codecs in `src/IdentityAlphabets.cs` (R2, R3): per alphabet its characters in ASCII order, base, `SuffixBits(int characters)` = `floor(log2(base^characters))` (exact, from a precomputed table, `<= 128`) and longest suffix; `Write(UInt128 value, Span<char> destination)` most significant first, padded with the first character; `TryRead(ReadOnlySpan<char>, out UInt128 value, out int invalidPosition)` upper-casing, a value at or above `2^bits` refused; Crockford with 5-bit shifts and the forgiving read (I, L → 1; O → 0; U refused); the other alphabets only declared (US2, US3 implement them) (2026-11-29: `IdentityCodec` with a bit table from `BigInteger.GetBitLength` and an ASCII digit table holding Crockford's forgiving letters; `Full`, `Digits`, `Letters` have their characters and bits now, and throw `NotImplementedException` when written or read until US2 and US3)
- [x] T023 [US1] `IdentityOptions` in `src/IdentityOptions.cs` (R1, R7, R10, data model): the eight settings with the data model's defaults; setters throw `InvalidOperationException` when `IsReadOnly`; `internal IdentityLayout Lock(TimeProvider clock)` validating every rule (data model) and collecting every problem in one message; XML docs on each setting with its default and rule (2026-11-29: the options lock through an internal `Layout` property, set once with `Interlocked.CompareExchange`; a refused lock leaves them unlocked)
- [x] T024 [US1] `IdentityLayout` in `src/IdentityLayout.cs` (R8): prefix, separator (counted only with a prefix) and suffix characters; suffix bits; unit (seconds, else milliseconds); time, node, counter and filler bits; rate per unit; the refusal when time + node + counter exceed the suffix bits in both units, with the shortest suffix that would hold them (2026-11-29: the prefix packed first character most significant, codes 1-36 with 0 for no character, so packed prefixes compare like their text)
- [x] T025 [US1] `Messages` in `src/Messages.cs` (R9): every refusal and format message as a format string, the size message in FR-003a's order; the old `Messages.Identity` constants replaced (2026-11-29: durations in messages in their largest whole unit ("17 years", "12 hours"), times as `2026-01-01T12:00:00Z`)
- [x] T026 [US1] `IdentityFactory` in `src/IdentityFactory.cs` (R4-R6, R12): constructor (options locked, node id checked, `TimeProvider.System` by default, the epoch and lifetime checked against the clock); `NewIdentity()` with the state `long` (unit since the epoch, counter) by compare-and-swap, `max(now, last)`, `SpinWait` and the creation-rate event when the counter is full, refusal past the lifetime, packing `time | node | counter | filler` (filler from `RandomNumberGenerator.Fill` on a `stackalloc` span) (2026-11-29: a `lock` around the last unit and counter instead of a compare-and-swap on one `long`, since time and counter bits can exceed 63 together; the overflow event written once per wait)
- [x] T027 [US1] `Identity` in `src/Identity.cs` (R11): fields (packed prefix `uint`, suffix `UInt128`, prefix and suffix lengths, alphabet, separator); `Equals`, `GetHashCode` (`HashCode.Combine` over prefix, suffix halves, lengths, alphabet), `CompareTo` and the six operators; the old constructor, `Alphabet`, `MaxPrefixLength`, `MaxSuffixLength` removed (2026-11-29: prefix length, suffix length and alphabet packed into one `_shape` field, and a multiply-fold hash: `Equals` and `GetHashCode` were slower than the baseline with five fields and `HashCode.Combine`)
- [x] T028 [US1] Text in `src/Identity.Text.cs` (R3, R10, R11): `ToString()` with `string.Create` (prefix, separator only with a prefix, suffix); `Parse` and `TryParse` with the options (trim, prefix and separator from the options, suffix through the codec, errors with the character and position); `GetNode(IdentityOptions)`; `ToString(string)` removed (2026-11-29: positions in messages are 1-based in the text as given)
- [x] T029 [US1] `src/Identity.EventSource.cs`: keep the creation-rate overflow event; remove the lifetime overflow event (2026-11-29: `Overflow(int nodeId)` counts and writes the event; the lifetime overflow event and its name removed)
- [x] T030 [US1] Delete `src/Profile.cs`, `src/Identity.Suffix.cs` and `src/Identity.Clock.cs`; `InternalsVisibleTo("Forestry.Raindrop.Tests")` moves to `src/Identity.cs` if still needed (2026-11-29: deleted; `InternalsVisibleTo` moved to `src/Identity.cs`)
- [x] T031 [US1] Run `dotnet test Forestry.Raindrop.slnx`: T008-T017 pass, 0 build warnings (XML docs on every public member, D0); then the performance gate (T018 against R15) (2026-11-29: 50 tests pass, 0 warnings in Debug and Release; performance gate passes: create 131 ns and 0 bytes (baseline 999 ns, 104 bytes), `ToString` 112-145 ns (277), parse 30 ns (164), `Equals` 7.5-8.5 ns (8.6), `GetHashCode` 13 ns (25.5). One test change: T013's waiting test is async (xUnit's analyzer refuses blocking waits), and T018's time test takes the fastest of three runs, since `Equals` swung from 7.8 to 11.6 ns between single runs)

**Checkpoint**: Crockford identities from options and factories, locked, time-ordered, explained when refused.

---

## Phase 2: User Story 2 - Digit-only identities (Priority: P1) (#163)

**Goal**: The `Digits` alphabet: 8-digit identities without prefix or separator for #155 (R2, R3).

**Independent Test**: digits, no prefix, no separator, length 8: exactly 8 digits, unique, ordered, read
back equal (quickstart 6).

### Test shells for User Story 2 ⚠️

- [x] T032 [P] [US2] Digits in `test/Identity.Alphabets.Tests.cs` (US2-1, US2-3, SC-003, quickstart 6): `Alphabet Digits`, `Prefix ""`, `Separator null`, `Length 8`, `Epoch` = the clock's now minus one hour, `Lifetime` 12 hours, `CreationRate 1000`: 1,000 identities within one second (real clock) are 8 characters `0`-`9`, all distinct, sorted by creation; the same options with `Lifetime` 17 years → refused, the message naming the shortest length that holds it (2026-11-29: `ContractNumbers(now)` helper; the refusal names 39 bits and the shortest, 12 digits; it already passes, since US1 computes every alphabet's layout)
- [x] T033 [P] [US2] Digits text in `test/Identity.Text.Tests.cs` (US2-2, US2-4): round trip without prefix and separator; with a prefix `CTR` and no separator; `"1234567A"` → `FormatException` naming `A` at position 8; a value of 8 digits above `2^bits` → `FormatException` (2026-11-29: also `67108863` (2^26 - 1) read and `67108864` refused)
- [x] T034 [P] [US2] Digits bits in `test/Identity.Alphabets.Tests.cs` (FR-012, R2): `SuffixBits` for 1, 8, 38 digits are 3, 26, 126; 39 digits refused as longer than 128 bits (2026-11-29: also 12 digits = 39 bits; through the internal `IdentityCodec`; passes already)
- [x] T035 [P] [US2] Digits uniqueness in `test/Identity.Factory.Tests.cs` (SC-001 for digits): T014's run with `Alphabet Digits` and a length that holds it (24) (2026-11-29: done; 6 shells fail until T037 writes and reads digits, 4 pass already)

### Review gate

- [x] T036 [US2] **Test review gate**: the developer reviews T032-T035 on the board (#163) before T037 (C5) (developer, 2026-11-29: passed with no changes)

### Implementation for User Story 2

- [x] T037 [US2] `Digits` codec in `src/IdentityAlphabets.cs` (R3): write by dividing a `UInt128` by 10 from the last character back, read by multiplying and adding, checked against `2^bits` (2026-11-29: one division path for alphabets whose size is not a power of two (`UInt128.DivRem` per character when writing, multiply and add when reading); the full alphabet and letters only still refuse until US3)
- [x] T038 [US2] Run `dotnet test Forestry.Raindrop.slnx`: T032-T035 and every US1 test pass; then the performance gate (2026-11-29: 62 tests pass, 0 warnings; performance gate passes: create 141 ns, `ToString` 115 ns, parse 40 ns, `Equals` 9.2 ns, `GetHashCode` 13.7 ns)

**Checkpoint**: #155's masked contract numbers can be generated.

---

## Phase 3: User Story 3 - The full alphabet and letters only (Priority: P2) (#164)

**Goal**: The `Full` (`0-9`, `A-Z`) and `Letters` (`A-Z`) alphabets (R2, R3; clarification 3).

**Independent Test**: as US1 with each alphabet: characters, uniqueness, order, round trip (quickstart 7).

### Test shells for User Story 3 ⚠️

- [x] T039 [P] [US3] Full and letters in `test/Identity.Alphabets.Tests.cs` (US3-1, US3-2, quickstart 7): identities use only their alphabet's characters (full may contain I, L, O, U; letters no digit); 17 years, 32 per second and 64 nodes fit in 8 full-alphabet characters as in Crockford, and a combination that needs 9 Crockford characters fits in 8 full ones; `SuffixBits` for full 24 = 124 and letters 27 = 126; 25 full and 28 letters refused (2026-11-29: letters need 9 characters (42 bits) for the sample, so its identities are 13 long; the 41-bit case is 17 years, 64 per second and 64 nodes: refused in 8 Crockford characters (shortest 9), fits in 8 full ones; the bit and refusal tests pass already)
- [x] T040 [P] [US3] Text across alphabets in `test/Identity.Text.Tests.cs` (US3-3, FR-016): full and letters round trips; text in one alphabet read with another's options fails with a format error unless every character belongs to both and the value fits; an identity read with the full alphabet's options is not equal to the same text read as Crockford (moved from T016); full-alphabet `I`, `L`, `O` are their own letters (no forgiving read) (2026-11-29: Crockford's `FOR-0000000Z` and the full alphabet's are different identities; `U` refused by Crockford, read by the full alphabet; `FOR-0000ILOU` in the full alphabet is its own letters)
- [x] T041 [P] [US3] Uniqueness in `test/Identity.Factory.Tests.cs` (SC-001 for full and letters): T014's run with each alphabet (2026-11-29: done; 8 shells fail until T043, the layout ones pass)

### Review gate

- [x] T042 [US3] **Test review gate**: the developer reviews T039-T041 on the board (#164) before T043 (C5) (developer, 2026-11-29: passed with no changes)

### Implementation for User Story 3

- [x] T043 [US3] `Full` and `Letters` codecs in `src/IdentityAlphabets.cs` (R3): division by 36 and 26, characters in ASCII order (`0-9A-Z`, `A-Z`) (2026-11-29: the division path written in US2 now serves both; the guard refusing them until US3 removed)
- [x] T044 [US3] Run `dotnet test Forestry.Raindrop.slnx`: T039-T041 and every earlier test pass; then the performance gate (2026-11-29: 76 tests pass, 0 warnings; performance gate passes: create 132 ns, `ToString` 121 ns, parse 33 ns, `Equals` 7.7 ns, `GetHashCode` 13 ns)

**Checkpoint**: four alphabets, each unique, ordered and readable.

---

## Phase 4: User Story 4 - Learn to choose an identity from the README (Priority: P2) (#165)

**Goal**: A README a developer can follow alone (FR-020, D0, R16).

**Independent Test**: every README example compiles and gives what it shows (SC-006, quickstart's
documentation check).

### Test shells for User Story 4 ⚠️

- [x] T045 [P] [US4] README examples in `test/Identity.Readme.Tests.cs` (US4-1, SC-006): each code example the README will show (Crockford with `FOR`; #155's masked contract numbers; configuration binding) as a test asserting the shape the README shows (e.g. `^\d{8}$`, `^FOR-[0-9A-HJKMNP-TV-Z]{8}$`); added beside R14's files because its examples are the README's, not an area's (2026-11-29: five examples between `// README:` and `// END README`: first identities, reading back, masked contract numbers, options that do not fit (the message word for word), configuration with two named options; they pass already; `Microsoft.Extensions.Options.ConfigurationExtensions` added to the tests for `Configure<T>(name, section)`)

### Review gate

- [x] T046 [US4] **Test review gate**: the developer reviews T045 on the board (#165) and the README outline (sections of T047) before T047 (C5) (developer, 2026-11-29: passed: the five examples and the 13-section outline)

### Implementation for User Story 4

- [x] T047 [US4] `README.md` rewritten (FR-020, R16): what an identity is made of (prefix, separator, suffix; time, node, counter, filler); choosing options, each setting with its default; how the prefix and separator take their characters first, with the refusal message as an example; the alphabets table (characters, bits per character, longest suffix, when to choose); why Crockford (fewer bits to save space, the reason Raindrop was built with it; no characters to mistake; I, L, O forgiven, U refused) with a link to crockford.com/base32.html; the epoch and lifetime, and why short identities need a recent epoch; node ids (Service Fabric example, Kubernetes: a StatefulSet's pod ordinal) and why two factories must not share a node id; the prefix's history (Biometria); #155's masked contract numbers; the T045 examples verbatim (2026-11-29: written to the outline; the identity broken down is a real one, `FOR-0058R050` (one day after the epoch, node 5, counter 0); every example matches its test word for word, checked by extracting the `// README:` regions; the refusal example shows the options in code and the message as a quote, so the test now throws outside its README region)
- [x] T048 [P] [US4] `ARCHITECTURE.md` (R16): the layout, writing most significant first, time from the epoch, waiting and the clock going backwards, locking; it summarizes research R2-R8 and points to it as the truth (2026-11-29: done)
- [x] T049 [US4] Run `dotnet test Forestry.Raindrop.slnx`: T045 passes with the README's examples (2026-11-29: 81 tests pass)

**Checkpoint**: Raindrop explains itself.

---

## Phase 5: Polish & Cross-Cutting Concerns

- [x] T050 [P] `CHANGELOG.md`: a `1.0.0-beta.3 (Unreleased)` entry with Breaking Changes (`Profile`, static `NewIdentity`, `Identity(string)`, `ToString(string)`, written most significant first, the layout's order) and Features Added (options, factory, alphabets, epoch, `TimeProvider`, refusals explained); the version itself is set by #161 (2026-11-29: done)
- [x] T051 [P] Package description and tags in `src/Forestry.Raindrop.csproj` (identity, snowflake, unique id, distributed, crockford) for #161's package page (2026-11-29: description and space-separated tags; Raindrop is not a shipping library yet (`IsShippingLibrary`), so it does not pack until #160 adds it to the pack and release matrices)
- [x] T052 Validate `quickstart.md` end to end (every scenario covered by a passing test); tick `checklists/requirements.md`; spec status Implemented in `spec.md`; sync #162-#165's Requirements with this file (2026-11-29: quickstart scenarios 1-11 each covered by a passing test (Options, Factory, Alphabets, Text, Services, Performance), the documentation check by `Identity.Readme.Tests.cs`; 81 tests and the performance gate pass, 0 warnings in Debug and Release; requirements checklist all ticked; spec status Implemented; #162-#165 synced)
- [x] T053 Pull request to `main` (the developer merges); then #161 can start once #160 is done (2026-11-29: #166)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 0**: T001 before any shell; T002 before any source change (it measures today's code).
- **US1 (Phase 1)**: first; every other story needs its options, factory and Crockford codec.
- **US2 (Phase 2)** and **US3 (Phase 3)**: each needs only US1; independent of each other (separate
  codecs, separate tests).
- **US4 (Phase 4)**: after US1-US3 (it documents them).
- **Polish**: after US4.

### Within Each Story

Shells → review gate → implementation → test run → performance gate. In US1: T021-T022 (alphabet,
codec) and T024-T025 (layout, messages) before T023 (options use the layout) and T026-T028 (factory and
text use all of them).

### Parallel Opportunities

- Phase 0: T003-T007 in parallel after T002.
- US1 shells T008-T018 are all [P] (different files, or independent tests in one file).
- After US1, US2 and US3 in parallel.
- In US4, T048 beside T047.

## Parallel Example: after User Story 1

```text
US2: T032-T035 shells (digits) in Identity.Alphabets.Tests.cs, Identity.Text.Tests.cs, Identity.Factory.Tests.cs
US3: T039-T041 shells (full, letters) in the same files, separate tests
```

## Implementation Strategy

### MVP First (User Story 1 Only)

US1 alone replaces `Profile` with options and factories, fixes the wrap and the text order, and keeps
Crockford identities as the default.

### Incremental Delivery

US1 → US2 (#155 can generate its contract numbers) → US3 (all four alphabets) → US4 (README) → polish
and PR. Each story ends green, with its gate closed by the developer.

## Notes

- `tasks.md` is the truth (G0); #159's checklist mirrors it.
- Design changes found while implementing go back to research.md and the spec first (C6, G0).
