---

description: "Task list for Forestry.StanForD.Harvesting, identified by StanForD's keys (spec 003)"
---

# Tasks: Forestry.StanForD.Harvesting, identified by StanForD's keys

**Input**: Design documents from `specs/003-stanford-identification/` (plan.md, spec.md, research.md R23-R37,
data-model.md, contracts/public-api.md, contracts/diagnostics.md, contracts/adx-stanford.md, quickstart.md) and
`.specify/memory/constitution.md` 1.1.0, amended to 2.0.0 here (T002).

**Prerequisites**: R23-R36 confirmed by the developer (C7, T001).

**Board**: feature #188.

**Tests**: Required (constitution C6). In every code phase: test shells first, one per acceptance scenario,
quickstart row or reaction; then a **test review gate** (the developer reviews the shells before any code); then
implementation. A phase's shells may not compile until its implementation.

- **Tests follow A4**: steps labelled `// Arrange`, `// Act`, `// Assert`; handwritten fragments for behaviour, the
  committed masked samples (or `STANFORD_HPR_FOLDER`) for end-to-end and sample-wide counts.
- **No real value in anything committed** (S1): only masked sample names and values; diagnostic payloads carry no
  document value (R30).
- **Moves keep history**: files move with `git mv`, then change, so a moved file's history follows it.

**Organization**: Setup (constitution, the new package, baselines), US1 (P1, the move with no behaviour change),
Forestry.StanForD's tools (blocks US2 and US3), US2 (P1, `Id` from StanForD's keys and the two checks), US3 (P1, the
values every interpretation needs), US4 (P2, Forestry.ADX.StanForD), then Polish.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US4)
- Paths are relative to the repository root; `StanForD/` stands for `sdk/stanford/Forestry.StanForD/` and
  `Harvesting/` for `sdk/stanford/Forestry.StanForD.Harvesting/`

## Not in this spec

The Identity Observer, its manifest and the papiNet and Forestry AI interpretations as configurations (Forestry.ADX,
#190, #191); Forwarding; required members (#196); a converter per member and key types wider than `int` (#197); the
.NET SDK bump to 10.0.404.

---

## Phase 1: Setup

- [x] T001 Developer confirms R23-R36 (C7); any change goes into research.md and the contracts first (developer, 2026-12-09: all confirmed)
- [x] T002 Constitution 2.0.0 in `StanForD/.specify/memory/constitution.md` (R33, FR-011, FR-013, FR-015, FR-017): scope "the packages `Forestry.StanForD` and `Forestry.StanForD.Harvesting` in `sdk/stanford/`"; C1 "Every metric identified": every type extending `Metric` carries an identification, its machine key plus the keys making it unique within the machine, context-only telemetries carry none; A1: Forestry.StanForD.Harvesting references Forestry.StanForD, no third-party packages; Definitions: *Telemetry type* is mechanical (deserialization materialises only telemetries), new *Metric* and *Context-only telemetry*, *Key* "the machine key is meant as a GUID", *Identification* StanForD's intent constructed per message package; Sync Impact Report and version line (2026-12-09: done; the amendment entry records the change, as in 1.0.0-1.1.0; also the intro line names both packages; MAJOR, not MINOR, since C1 is redefined (developer, 2026-12-09))
- [x] T003 Baselines before anything changes (R36, SC-005, SC-006): run Forestry.ADX.StanForD's `PerformanceTests` (`sdk/azure/Forestry.ADX.StanForD/test/Performance.runsettings`) and the Harvesting sample over all local documents, and record per-stem time; record each committed masked sample's stem and log counts in `Harvesting/test/Fixtures/SampleCounts.cs` (masked file names only) and the local totals (246 documents, 35,605 distinct stems) in research.md R36 (2026-12-09: done; `ADX.StanForD`'s `PerformanceTests` measures memory, not time, so per-stem time is measured by `baseline.cs` in this folder: median 301 µs; 246 documents, 90,374 stems (35,605 distinct), 246,544 logs; see R36)
- [x] T004 [P] Package skeleton (R34): `Harvesting/Directory.Build.props` as Forestry.StanForD's (shipping library), `Harvesting/CHANGELOG.md`, `Harvesting/src/Forestry.StanForD.Harvesting.csproj` (`$(RequiredTargetFrameworks)`, project reference to `StanForD/src/Forestry.StanForD.csproj`), `Harvesting/test/Forestry.StanForD.Harvesting.Tests.csproj` with `Forestry.StanForD.Harvesting.Tests.runsettings` as Forestry.StanForD's, and `Harvesting/Forestry.StanForD.Harvesting.slnx` holding both; the existing `Harvesting/README.md` stays until T017 (2026-12-09: done; `test/Fixtures/SampleCounts.cs` from T003 is its first file)
- [x] T005 [P] `build-test` entry `Forestry.StanForD.Harvesting` with `sdk/stanford/Forestry.StanForD.Harvesting/Forestry.StanForD.Harvesting.slnx` in `.github/workflows/ci.yml` (R34); no `pack` entry, as Forestry.StanForD has none (2026-12-09: done)
- [x] T006 `dotnet build` of the new solution passes with empty projects, and `dotnet pack Harvesting/src/Forestry.StanForD.Harvesting.csproj -o artifacts/local` succeeds (FR-012) (2026-12-09: done; build 0 warnings, the empty test project runs no tests, the package packs)

---

## Phase 2: User Story 1 - Harvesting in a package of its own (Priority: P1) 🎯 MVP

**Goal**: everything only Harvesting documents use moves to Forestry.StanForD.Harvesting, with no behaviour change
(R23, R24); its users switch (FR-010, FR-012).

**Independent Test**: the masked samples give the same stems and logs, member by member, through the new package;
Forestry.StanForD holds no stem, log or Harvesting policy (quickstart 1, 2).

### Test shells for User Story 1 ⚠️

- [x] T007 [P] [US1] `StanForD/test/PublicSurfaceTests.cs` (US1-2, quickstart 2): Forestry.StanForD's exported types hold the machine, the four definitions, the definition parts, `StanForDCategoryAttribute`, the enum converter, `StanForDContext` and `StanForDOptionsExtensions`, and no `Stem`, `Log`, `HarvestedProductionHeader`, `HarvestingOptions`, `UnmatchedOccurrence`, `CuttingReason`, `ProcessingCategory` or `CoordinateReferenceSystem`; `Metric` and `PolicyReaction` are added to the expected list in T026 (2026-12-09: written; compiles and fails until the move; expects the enum converter public too)
- [x] T008 [P] [US1] `Harvesting/test/SampleCountsTests.cs` (US1-1, SC-006, quickstart 1): every committed masked sample deserialized with `AddHarvesting` gives T003's stem and log counts; with `STANFORD_HPR_FOLDER`, the local totals (2026-12-09: written; reads each committed sample's plain XML by path; the local totals in a `[LocalSamplesFact]`, skipped without the 246 compressed documents)
- [x] T009 [P] [US1] `Harvesting/test/PublicSurfaceTests.cs` (US1-2): the moved types are public in namespace `Forestry.StanForD.Harvesting` (R23) (2026-12-09: written)

### Review gate

- [x] T010 [US1] **Test review gate**: the developer reviews T007-T009 on the board (#188) before T011 (C6) (developer, 2026-12-09: shells and the two types made public approved)

### Implementation for User Story 1

- [x] T011 [US1] `StanForD/src/StanForDContext.cs` (R24): the lookups of `StanForD/src/Policies/Harvesting.cs` that are not about Harvesting, made public: `Machine`, `MachineUserID` (fails when missing, as today), `Object`, `RequireDefinition<TDefinition>`; signatures as `contracts/public-api.md` (without `MachineKey`, added in T041); `Contract` still throws for a missing contract until T044; `Stem`, `StemTelemetry`, `HarvestingCreationTime` stay behind for T013 (2026-12-09: done; `StanForDContext.Machine` added; Harvesting's own `Object(stem, …)` checks the stem's object key, then calls `StanForDContext.Object`)
- [x] T012 [US1] `StanForD/src/StanForDOptionsExtensions.cs` (R24): `AddStanForD(this DeserializeXmlOptions, Action<StanForDOptions>? configure = null)` registering the machine, the four definitions, their parts, `MachinePolicy`, `CommonDefinitionPolicy<T>`, `DefinitionPartPolicies` and the enum converter factory, taken out of `HarvestingOptions.cs`; `StanForDOptions` is an empty sealed class until T025; `StanForDEnumConverter<TEnum>` and `StanForDCategoryAttribute.Members<TTelemetry>` made public, since the moved code uses them from another assembly (R24) (2026-12-09: done; `MachinePolicy` lived in `IdentificationPolicies.cs`, so it stays as `StanForD/src/Policies/MachinePolicy.cs`; doc references in `StanForDCategoryAttribute` to `Stem`, `Log` and `HarvestingOptions` became plain text)
- [x] T013 [US1] Move with `git mv` per R23's table to `Harvesting/src/`: `Metrics/Stem.cs`, `Metrics/Log.cs`, `HarvestedProductionHeader.cs`, `Parts/StemMetricParts.cs`, `Parts/LogMeasurements.cs`, `Policies/StemMetricPolicies.cs`, `Policies/ConditionalMappingPolicies.cs`, `Policies/IdentificationPolicies.cs`, `Policies/DocumentPolicies.cs`, `Policies/DimensionPolicies.cs`, the Harvesting part of `Policies/Harvesting.cs` (`Stem`, `StemTelemetry`, `HarvestingCreationTime`, `Contract`), `CuttingReason.cs`, `ProcessingCategory.cs`, `CoordinateReferenceSystem.cs`, `HarvestingOptions.cs`; namespace `Forestry.StanForD.Harvesting`; moved policies call `StanForDContext`; `AddHarvesting` calls `AddStanForD` first; `Identification.cs` stays in Forestry.StanForD unchanged until T028 (2026-12-09: done; `Policies/Harvesting.cs` became `Policies/HarvestingContext.cs`, class `HarvestingContext`, since a class named `Harvesting` would hide the namespace `Forestry.StanForD.Harvesting`; it carries its own one-line `Enclosing<T>` lookup, internal in Forestry.StanForD)
- [x] T014 [US1] Move tests with `git mv` to `Harvesting/test/` (R35): `ConditionalMappingTests`, `DimensionTests`, `DocumentTests`, `EndToEndTests`, `IdentificationTests`, `MaskedSamplesTests`, `ObservingSamplesTests`, `RealDocuments.cs`, `RealDocumentsTests`, `RoundTripTests`, `StemMetricTests`, `TelemetryShapeTests`, `StanForDEnumTests` (it tests Harvesting's enums through `AddHarvesting`), `Fixtures/` and `Fragments/` (2026-12-09: done; the JSON Lines reference, the fragments and the spec 001 data-model link moved to the Harvesting test project; Forestry.StanForD's tests hold `PublicSurfaceTests` only, until the tools' tests)
- [x] T015 [P] [US1] Users switched (FR-012): `sdk/azure/Forestry.ADX.StanForD/src/Forestry.ADX.StanForD.csproj`, `samples/stanford/harvesting/src/Forestry.Samples.StanForD.Harvesting.csproj` and `samples/stanford/masking/test/Forestry.Samples.StanForD.Masking.Tests.csproj` reference Forestry.StanForD.Harvesting; `using Forestry.StanForD.Harvesting;` in `HarvestingBlobDefinition.cs`, `HarvestingUpload.cs`, `HarvestingUploadTests.cs`, `KustoTests.cs`, `HarvestingSample.cs` and `MaskingTests.cs` (2026-12-09: done; both `using Forestry.StanForD;` and `using Forestry.StanForD.Harvesting;`)
- [x] T016 [US1] Run every affected solution: `StanForD/Forestry.StanForD.slnx`, `Harvesting/Forestry.StanForD.Harvesting.slnx`, `sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx`, `samples/stanford/Forestry.Samples.StanForD.slnx`: T007-T009 pass and every moved test passes unchanged (US1-1, US1-3) (2026-12-09: done; Forestry.StanForD 2 passed; Harvesting 100 passed, 1 skipped (needs `STANFORD_HPR_FOLDER`); samples 102 passed, 1 skipped; Forestry.ADX.StanForD 41 passed after Forestry.ADX's constitution 1.2.1 named Forestry.StanForD.Harvesting in A1)
- [x] T017 [P] [US1] `Harvesting/README.md` rewritten from its goals (US1-4, FR-020, FR-021): what the package holds and that it builds on Forestry.StanForD; validation goals: keep "the creation date is present", drop "the machine user ID, when present, is a number", "neither too old nor in the future", "made of digits" and "each document repeats the previous document's last stem"; the machine key goal replaced by FR-018's setting (filled in T048) (2026-12-09: done; the usage sections of Forestry.StanForD's README moved here; "repeats the previous document's last stem" became "the same stem can come out of more than one document")
- [x] T018 [P] [US1] `StanForD/README.md` and `StanForD/ARCHITECTURE.md`: what stays (shared dimensions, their policies, the tools for message packages) and that Harvesting lives in Forestry.StanForD.Harvesting; `StanForD/CHANGELOG.md` and `Harvesting/CHANGELOG.md` entries for the move (2026-12-09: done; Forestry.StanForD's README keeps what it holds, Identification (rewritten in US2), scope, status and tests)

**Checkpoint**: two packages, same output; nothing in identification has changed yet.

---

## Phase 3: Forestry.StanForD's tools (blocks US2 and US3)

**Goal**: `Metric`, `Identification.Create`, `PolicyReaction`, `StanForDOptions` with the two settings, and the
`Forestry-StanForD` event source (R25, R26, R30, R31).

**Independent Test**: the tools' unit tests pass without any Harvesting document.

### Test shells for the tools ⚠️

- [x] T019 [P] `StanForD/test/IdentificationCreateTests.cs` (FR-014, R25): `Create("M", 619254)` is `"M_619254"`; `Create("M", 619254, 3)` is `"M_619254_3"`; keys in order, invariant culture; a machine reference holding `_` kept as written; `Delimiter` is `'_'`; an empty machine reference throws `ArgumentException` (2026-12-09: written; `Create` declared, throwing until T027; 6 fail as expected)
- [x] T020 [P] `StanForD/test/MetricTests.cs` (FR-016, R26): `Metric` is public, abstract, extends `Telemetry`; `Id` is a `string` marked `required` (`RequiredMemberAttribute`); Forestry.Serialization constructs a `Metric` subclass from a fragment without C#'s `required` getting in the way (2026-12-09: written; `Metric` declared as in the contract so the shell compiles; all 3 pass already, including the construction by Forestry.Serialization despite `required`; T024 adds its documentation)
- [x] T021 [P] `StanForD/test/StanForDEventSourceTests.cs` (FR-019, R30, `contracts/diagnostics.md`): an `EventListener` enabled at `Warning` for `Forestry-StanForD` sees `MachineKeyNotGuid` (id 1, payload `machine` only) and `ContractNumberMissing` (id 2, payload `machine` and `objectKey` only), both at level Warning (2026-12-09: written; the event source declared in `src/Diagnostics/StanForDEventSource.cs` with empty methods; both fail until T026 writes the events)
- [x] T022 [P] `StanForD/test/StanForDOptionsTests.cs` (R31): `PolicyReaction` is `Fail`, `Warn`, `Ignore`; `StanForDOptions.MachineKeyNotGuid` defaults to `Fail`, `ContractNumberMissing` to `Warn`; `AddStanForD`'s `configure` sets both (2026-12-09: written; `PolicyReaction` and the two settings declared without defaults; the defaults test fails until T025; T007's expected list gains `Metric` and `PolicyReaction` now rather than in T026)

### Review gate

- [x] T023 **Test review gate**: the developer reviews T019-T022 before T024 (C6) (developer, 2026-12-09: "they pass", including the surface declared early)

### Implementation of the tools

- [x] T024 [P] `StanForD/src/Metric.cs` (R26): `public abstract class Metric : Telemetry { public required string Id { get; set; } }`; doc comment: "what is written out extends `Metric`", the term "telemetry" being mechanical (FR-017) (2026-12-09: done)
- [x] T025 [P] `StanForD/src/PolicyReaction.cs` and `StanForD/src/StanForDOptions.cs` (R31): `public enum PolicyReaction { Fail, Warn, Ignore }`; `MachineKeyNotGuid = PolicyReaction.Fail`, `ContractNumberMissing = PolicyReaction.Warn` (2026-12-09: done)
- [x] T026 [P] `StanForD/src/Diagnostics/StanForDEventSource.cs` (R30): internal sealed `EventSource` named `Forestry-StanForD`, `[Event(1, Level = EventLevel.Warning)] MachineKeyNotGuid(string machine)`, `[Event(2, Level = EventLevel.Warning)] ContractNumberMissing(string machine, int objectKey)`; first check System.ClientModel's event source name and logging options and note in R30 whether they change a name (R30 "to confirm while implementing"); T007's expected list gains `Metric` and `PolicyReaction` (2026-12-09: done; System.ClientModel's source is `System.ClientModel` and its `ClientLoggingOptions` concern HTTP message logging; the name stays, noted in R30; T007's list gained the two types at the shells)
- [x] T027 `StanForD/src/Identification.cs` gains `Delimiter` and `Create(string machineReference, params ReadOnlySpan<int> keys)` (R25): one allocation with `string.Create`, invariant culture, `ArgumentException` for an empty machine reference; the `Format` overloads stay until T042 removes their last use (2026-12-09: done; one allocation: the delimiters and keys written into a stack buffer sized up front, then one string)
- [x] T028 Run `StanForD/Forestry.StanForD.slnx`: T019-T022 pass (2026-12-09: done; 17 passed; Harvesting builds)

**Checkpoint**: the tools exist; nothing uses them yet.

---

## Phase 4: User Story 2 - Id is StanForD's keys (Priority: P1)

**Goal**: stems and logs extend `Metric`; `Id` is `{MachineKey}_{StemKey}` and `{MachineKey}_{StemKey}_{LogKey}`;
definitions lose `Id`; the machine key is required and checked for a GUID; a missing contract no longer stops
identification (FR-001 to FR-003, FR-006, FR-016, FR-018, FR-022; R27-R29).

**Independent Test**: two documents of one machine repeating a stem give the same `Id`, made of the keys; another
machine with the same stem key gives another (quickstart 3-8).

### Test shells for User Story 2 ⚠️

- [x] T029 [P] [US2] `Harvesting/test/IdentificationTests.cs` rewritten (US2-1 to US2-4, FR-002, FR-006): a stem's `Id` is `{MachineKey}_{StemKey}`, a log's `{MachineKey}_{StemKey}_{LogKey}`; the stem repeated in `MinimalHarvesting.xml` and `MinimalHarvestingNext.xml` has one `Id`; two machines with equal stem keys give different `Id`s; a GUID key and an 18-digit key used as written, neither rejected with Harvesting's defaults; a `MachineKey` holding `_` used as written; a missing or empty `MachineKey` fails, naming the stem and the key, with every `MachineKeyNotGuid` setting; a stem whose object has no contract still gets its `Id` (2026-12-09: rewritten; the spec 001 tests still valid kept (log keys per stem, missing user id, undefined definitions, same document twice, only stems and logs); 18 fail until T037-T044)
- [x] T030 [P] [US2] `Harvesting/test/KeyRangeTests.cs` (edge case "a key above `int`'s range"): a fragment with `StemKey` 2147483648 fails with Forestry.Serialization's conversion error naming `StemKey`, where it is and `Stem` (2026-12-09: written; passes already: Forestry.Serialization's `FormatException` names `StemKey`, where it is and `Stem`, but not the value)
- [x] T031 [P] [US2] `StanForD/test/Fragments/MachineAndObject.xml` (a machine with key, user and owner ids, one object with a contract, one without) and `StanForD/test/MachineKeyPolicyTests.cs` (FR-018, FR-019, quickstart 6), read with `AddStanForD` alone (R35): machine key `123456789012345678` with `Fail` throws `InvalidDataException` naming the machine's user id and "not a GUID"; with `Warn` one `MachineKeyNotGuid` event per machine and document; with `Ignore` none; a GUID with braces, in upper case or without dashes passes; the key set as written in every case (2026-12-09: written with `Fixtures/StanForDFragment.cs` (a test policy keeps the machine, which never comes out) and `Fixtures/StanForDListener.cs` (event-counting classes share one xUnit collection, since an event source is process-wide); `Machine.MachineKey` declared early; Fail and Warn fail until T038, Ignore and the GUID forms pass)
- [x] T032 [P] [US2] `StanForD/test/ContractNumberPolicyTests.cs` (FR-022, quickstart 8), same fragment: an object without a contract number with `Fail` throws naming the object key; with `Warn` one `ContractNumberMissing` event per object and document, payload the machine's user id and the object key; with `Ignore` none; an object with a contract raises nothing (2026-12-09: written; Fail and Warn fail until T039, Ignore and the object with a contract pass)
- [x] T033 [P] [US2] `Harvesting/test/HarvestingOptionsTests.cs` (FR-018, FR-022): `HarvestingOptions.MachineKeyNotGuid` defaults to `Ignore`, `ContractNumberMissing` to `Warn`, `Unmatched` to `Fail`; `AddHarvesting` passes both reactions on to the policies (a stem of a machine with an 18-digit key deserializes with defaults; with `MachineKeyNotGuid = Fail` it fails) (2026-12-09: written; the two settings declared early on `HarvestingOptions`; the defaults and Fail on the machine key fail until T043, Fail on a missing contract passes already since today's `Contract` throws)
- [x] T034 [P] [US2] Definitions without `Id` in `StanForD/test/PublicSurfaceTests.cs` (FR-003, R27): `ObjectDefinition`, `SpeciesGroupDefinition`, `ProductDefinition`, `OperatorDefinition` have no `Id`; `Stem` and `Log` extend `Metric` (2026-12-09: written; `Stem` and `Log` extending `Metric` checked in `Harvesting/test/PublicSurfaceTests.cs`, since Forestry.StanForD's tests cannot see them; all fail until T040 and T042)
- [x] T035 [P] [US2] Sample-wide in `Harvesting/test/MaskedSamplesTests.cs` (SC-001, SC-002, quickstart 4): distinct stem `Id`s equal distinct `MachineKey` + `StemKey` pairs (35,605 over the local samples with `STANFORD_HPR_FOLDER`); every copy of a stem has its copies' `Id` (2026-12-09: written; machine keys read from each document's XML, since `Stem.MachineKey` is US3's; the committed samples' test passes already, the local one (`LocalSamplesFact`) not run yet)

### Review gate

- [x] T036 [US2] **Test review gate**: the developer reviews T029-T035 on the board (#188) before T037 (C6) (developer, 2026-12-09: "passes", read as the code was created)

### Implementation for User Story 2

- [x] T037 [US2] `StanForD/src/Dimensions/Machine.cs` gains `MachineKey` (string, as written) (FR-001, R28) (2026-12-09: done; declared at the shells, documented now)
- [x] T038 [US2] `StanForD/src/Policies/MachineKeyPolicy.cs` (R28): a member policy on `Machine.MachineKey` overriding `Set`; `Guid.TryParse`; on a key that does not parse, as `StanForDOptions.MachineKeyNotGuid` says: `Fail` throws `InvalidDataException` naming the machine (its `MachineUserID` when read, otherwise "the machine") and "not a GUID"; `Warn` writes `MachineKeyNotGuid`; `Ignore` nothing; then `next` with the value as written; registered by `AddStanForD` (2026-12-09: done; a type-wide policy on `Machine` (its `Set` sees every member) checks once both the key and the user id are set, since a document writes the key first, or at completion without a user id; an empty key is left to T041; the message never holds the key)
- [x] T039 [US2] `StanForD/src/Policies/ObjectDefinitionPolicy.cs` (R29): chained after `CommonDefinitionPolicy<ObjectDefinition>`; when an object completes without a contract number, as `StanForDOptions.ContractNumberMissing` says: `Fail` throws `InvalidDataException` naming the object key; `Warn` writes `ContractNumberMissing` once; `Ignore` nothing; registered by `AddStanForD` (2026-12-09: done; the event names the machine from the enclosing `Machine`)
- [x] T040 [US2] `StanForD/src/Policies/CommonDefinitionPolicy.cs` and the four definitions in `StanForD/src/Dimensions/` (FR-003, R27): `Id` removed; the policy keeps checking the key and keeping the definition, no longer sets an identification nor reads the machine user id (2026-12-09: done; `CommonDefinitionPolicy` lost its key reader with the `Id`)
- [x] T041 [US2] `StanForDContext.MachineKey` (R28, FR-006): fails a stem or log when its machine has no key or an empty one, naming it and the missing key (2026-12-09: done)
- [x] T042 [US2] `Harvesting/src/Metrics/Stem.cs` and `Log.cs` extend `Metric` (their own `Id` removed); `Harvesting/src/Policies/IdentificationPolicies.cs` sets `Id = Identification.Create(StanForDContext.MachineKey(…), StemKey)` and `(…, StemKey, LogKey)`; the `Identification.Format` overloads removed from `StanForD/src/Identification.cs` (2026-12-09: done; `Id` now comes last when written, since it is inherited: Forestry.ADX.StanForD's `Harvesting.kql` moves `Id:string` to the end of `Stems` and `Logs` (JSON maps by name), and the Harvesting README's example follows)
- [x] T043 [US2] `HarvestingOptions` gains `MachineKeyNotGuid` (`PolicyReaction.Ignore`) and `ContractNumberMissing` (`PolicyReaction.Warn`), passed to `AddStanForD` by `AddHarvesting` (R28, R31) (2026-12-09: done)
- [x] T044 [US2] A missing contract no longer stops identification (R29): `Harvesting.Contract` returns an empty string instead of throwing, so `OperationalContractNumber` is empty (2026-12-09: done)
- [x] T045 [US2] `sdk/azure/Forestry.ADX.StanForD/test/HarvestingUploadTests.cs`: stems built with an object initializer set `Id` (R26) (2026-12-09: done; also the samples' `HarvestingSampleTests` split a log's `Id` on `Identification.Delimiter` instead of `-`)
- [x] T046 [US2] Run `StanForD/` and `Harvesting/` solutions: T029-T035 pass, with and without `STANFORD_HPR_FOLDER` (2026-12-09: done; Forestry.StanForD 32 passed; Harvesting 117 passed, 1 skipped, the local samples included (T035: 35,605); Forestry.ADX.StanForD 41 passed; samples 102 passed, 1 skipped. `STANFORD_HPR_FOLDER` is not set on this machine, so the run with the originals is the developer's)
- [x] T047 [P] [US2] `StanForD/README.md` "Identification" rewritten (US2-5, FR-007): StanForD's intent (a metric is its `MachineKey` plus the keys making it unique within the machine); sources: the V4p1 schema text and *Introduction to StanForD 2010* (draft, 2020-08-20, page 7); Skogforsk's answer summarised (GUIDs expected and, as far as it knows, implemented; *Virkesvärdestest 2025*), no person named; the samples, where the key's form follows the control system, not the manufacturer; the limits (keys hard coded, not registered, reused against StanForD); `Identification.Create` and the delimiter `_`, and why `_` is safe though the schema allows it in user ids (2026-12-09: done; no manufacturer named: "one manufacturer's control systems")
- [x] T048 [P] [US2] `Harvesting/README.md`: how stem and log `Id`s are constructed; papiNet's and Forestry AI's interpretations as configurations elsewhere (FR-007); the machine key setting and why its default is `Ignore`, the contract setting and why its default is `Warn` (FR-018, FR-022); listening to the `Forestry-StanForD` events (`contracts/diagnostics.md`) (2026-12-09: done; also Failing fast, Known problems, the example's `Id`s and "Where it is heading")

**Checkpoint**: `Id` is StanForD's; the checks react as set.

---

## Phase 5: User Story 3 - Every interpretation's values as dimensions (Priority: P1)

**Goal**: `MachineKey` and `MachineOwnerID` on `Machine`, `Stem` and `Log`, so every interpretation is built from
members alone (FR-001, FR-004, FR-005); and the tree's position when felled on `Stem` (FR-025, R37).

**Independent Test**: for each interpretation in the Context table, every value it names is a member of the stem or
log, set from the document (quickstart 12).

### Test shells for User Story 3 ⚠️

- [x] T049 [P] [US3] `Harvesting/test/DimensionTests.cs` (US3-1 to US3-4, FR-001, FR-025): a stem carries `MachineKey`, `MachineOwnerID`, `MachineUserID`, `StemKey`, `ObjectKey`, `OperationalContractNumber`, `HarvestingCreationTime`, `StemNumber`, `DBH` and `SpeciesGroupKey`; a log carries `MachineKey`, `MachineOwnerID`, `MachineUserID`, `StemKey`, `LogKey`, `OperationalContractNumber`, `HarvestingCreationTime`, `StemNumber`, `MachineLength` and both diameters over bark; `Machine` carries `MachineKey` and `MachineOwnerID`; a machine without `MachineOwnerID` gives an empty member and nothing fails; a stem with `StemCoordinates` of `receiverPosition` "Crane tip position when felling the tree" carries them as `AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude`, signed by category, beside unchanged `BaseMachine*`; the same with V4's "Attachment center"; a stem without them leaves them at their default and nothing fails; "Product position" stays ignored (a crane-tip `StemCoordinates` added to `Fragments/MinimalHarvesting.xml`, handwritten values) (2026-12-10: written; the machine's own members tested in `StanForD/test/MachineTests.cs`, since only that project's fixture keeps the machine, and they pass already, `Machine.MachineOwnerID` being declared (so read); the crane tip's position on stem 619255 and an owner id added to the fragments; spec 002's `AnotherReceiverPosition_ItShould_BeIgnored` became `AttachmentCenterPosition_ItShould_BeTheTreesPosition`, its position inserted for the first stem only; "Product position" and "Other" pass already; `TelemetryShapeTests` fails on the declared members until T054)
- [x] T050 [P] [US3] `Harvesting/test/InterpretationTests.cs` (SC-003, `data-model.md` "Interpretations from members alone"): one test per interpretation (StanForD, papiNet use case 05, Forestry AI): over the committed samples, every member it names is set on every stem and log, and the identities built from them are as many as the distinct stems and logs (2026-12-10: written; papiNet's identity corrected the same day to keys only, `MachineKey` + `ObjectKey` + `StemKey` (+ `LogKey`), the creation time identifying the document, not a stem (developer); only the members an identity is built from must be set, since DBH may be 0 and every sample writes an empty `MachineOwnerID`)

### Review gate

- [x] T051 [US3] **Test review gate**: the developer reviews T049-T050 before T052 (C6) (developer, 2026-12-10: "they pass")

### Implementation for User Story 3

- [x] T052 [US3] `StanForD/src/Dimensions/Machine.cs` gains `MachineOwnerID` (string, as written, empty when missing) (2026-12-10: done; read by name once declared at T049)
- [x] T053 [US3] `Harvesting/src/Metrics/Stem.cs` and `Log.cs` gain `MachineKey` and `MachineOwnerID`; `Stem` also gains `AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude` (`decimal`) with `[StanForDCategory("StemCoordinates/…", "receiverPosition", "Crane tip position when felling the tree", "Attachment center")]`, set by the existing coordinate policies (R37); `Harvesting/src/Policies/DimensionPolicies.cs` copies both from the machine around the stem or log (2026-12-10: done; `DimensionPolicies` copies `MachineKey` and `MachineOwnerID` from the machine beside `LoggingContractorBusinessID`; `MachineUserID`'s doc no longer says `MachineKey` is not read)
- [x] T054 [US3] Run `Harvesting/Forestry.StanForD.Harvesting.slnx`: T049-T050 pass; `TelemetryShapeTests` and `RoundTripTests` updated for the new members (spec 001's data model, which `TelemetryShapeTests` reads, gains them too) (2026-12-10: Forestry.StanForD 34 passed; Harvesting 126 passed, 1 skipped (`STANFORD_HPR_FOLDER` unset); `RoundTripTests` needed no change; spec 001's data model gained the members and lost the definitions' `Id`; samples 102 passed, 1 skipped; Forestry.ADX.StanForD's `KustoTests` fails on the new columns until T059)

**Checkpoint**: the Identity Observer (Forestry.ADX) has every value it needs.

---

## Phase 6: User Story 4 - Downstream keeps its meaning (Priority: P2)

**Goal**: Forestry.ADX.StanForD groups by named columns, uploads the new columns and holds the contract to digits
(FR-009, FR-022, FR-023; R32; `contracts/adx-stanford.md`). Forestry.ADX's constitution governs this package.

**Independent Test**: `KustoTests` and the quickstart counts (contract 03687424: 6,024 stems, 16,659 logs) are
unchanged (quickstart 9-11).

### Test shells for User Story 4 ⚠️

- [x] T055 [P] [US4] `sdk/azure/Forestry.ADX.StanForD/test/KustoTests.cs` (US4-1, SC-004): `Stems` and `Logs` declare `MachineKey:string` and `MachineOwnerID:string`, and `Stems` `AttachmentCenterLatitude:real`, `AttachmentCenterLongitude:real`, `AttachmentCenterAltitude:real` (FR-025), matching what is uploaded; `UniqueStems()` groups by `Contract, MachineUserID, StemKey, StemNumber, DBH, SpeciesGroupKey`, `UniqueLogs()` by `Contract, MachineUserID, StemKey, LogKey, StemNumber, MachineLength, MachineDiameterButtOverBark, MachineDiameterTopOverBark`, neither by `Id`; counts for contract 03687424 stay 6,024 and 16,659 (2026-12-10: written; the quickstart counts need the cluster (T062), so over the committed samples each function counts as many as the distinct `Id`s, passing already under today's grouping and guarding the change; `WipedComputer_ItShould_KeepNearlyAll` now reuses `StemKey` (and rebuilds `Id` with `Identification.Create`) rather than splitting `Id` on `-`)
- [x] T056 [P] [US4] `sdk/azure/Forestry.ADX.StanForD/test/HarvestingUploadTests.cs` (FR-022, FR-023, quickstart 9, 10): a stem or log with an empty contract fails with `InvalidDataException` naming it and saying the partitions and the Forestry AI interpretation need a contract; contracts `A/B` and `03-687` fail naming it and saying the contract must be digits; a contract of digits gives `…/contract={contract}/…` with nothing encoded and the `Contract` column equal to `OperationalContractNumber` (2026-12-10: written; today's partition tests moved from contracts `A`/`B` to `1001`/`1002`; also a trailing space and full-width digits fail; the digits upload test passes already, the samples' contracts being digits with a leading zero)
- [x] T057 [P] [US4] `sdk/azure/Forestry.ADX.StanForD/test/ReadmeTests.cs`: the README says why the contract is held to digits (FR-024) (2026-12-10: written; looks for a `## Contract numbers` section)

### Review gate

- [x] T058 [US4] **Test review gate**: the developer reviews T055-T057 before T059 (C6) (developer, 2026-12-10: "they pass")

### Implementation for User Story 4

- [x] T059 [US4] `sdk/azure/Forestry.ADX.StanForD/kusto/Harvesting.kql`: the two columns on `Stems` and `Logs`, and the three attachment center columns on `Stems`; `UniqueStems()` and `UniqueLogs()` by named columns, their comments saying this is the Forestry AI interpretation, not StanForD's `Id` (R32) (2026-12-10: done; columns placed where the members are declared, as the uploaded order requires)
- [x] T060 [US4] `sdk/azure/Forestry.ADX.StanForD/src/HarvestingBlobDefinition.cs`: fail an empty contract and a contract holding anything but digits (0-9), with the messages of `contracts/adx-stanford.md`; the machine part of a file name unchanged (FR-023) (2026-12-10: done; checked once per contract, when its partition is first made; a log is named "Log {LogKey} of stem {StemKey}"; `char.IsAsciiDigit`, so full-width digits fail; two blob-name tests still on contract `A` moved to `1001`, missed in T056)
- [x] T061 [US4] `sdk/azure/Forestry.ADX.StanForD/README.md` and `CHANGELOG.md`: the new columns, the functions by named columns, the contract held to digits and why (StanForD does not define its form; the Swedish market; path, partition column and telemetry equal) (2026-12-10: done; README "Contract numbers" section, the interpretation named in "Counting each stem and log once"; CHANGELOG under 1.0.0-beta.1, unreleased)
- [x] T062 [US4] Run `sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx`: T055-T057 pass; on the real cluster when available, the quickstart counts (2026-12-10: Forestry.ADX.StanForD 59 passed, Forestry.ADX 75, samples 102 passed and 1 skipped; the quickstart counts on the real cluster still to run) (2026-12-11: on a Dev cluster in North Europe, `Dev(No SLA)_Standard_E2a_v4`, Sweden Central having no capacity, reading a storage account in Sweden Central, deleted the same day: `Harvesting.kql`'s four commands accepted; 20 documents of 03687424 and one of 03700739 give `UniqueStems() | where Contract == "03687424"` 6,024 and `UniqueLogs()` 16,659 for it, as in the quickstart, and 108 stems for 03700739; the tables hold 54,792 stems and 165,055 logs, the 03687424 documents' 54,684 and 164,800 plus the 03700739 document's 108 and 255)

**Checkpoint**: every story complete.

---

## Phase 7: Polish & Cross-Cutting Concerns

- [x] T063 [P] Where StanForD's documentation falls short (FR-024), in `StanForD/README.md` and `Harvesting/README.md`, each point with what the package does about it: the contract number's form undefined; the machine key required to be a GUID while some control systems write other forms; required-ness only in the schema's structure (`minOccurs`); the 2010 introduction a draft; key uniqueness spread over each key's description; keys typed `unsignedLong` (`LogKey` `positiveInteger`, unbounded) without grounds, held as `int` since 2.1 billion stems is beyond a machine's lifetime (#197) (2026-12-10: done; a table in Forestry.StanForD's README, a Harvesting list linking to it)
- [x] T064 [P] "Telemetry" is mechanical (FR-017) in both READMEs and the doc comments of `Machine` and the four definitions: context-only entities extend `Telemetry` because they give dimensions to the metrics, not because they are written out (2026-12-10: done; the four definitions and `Machine` in remarks; Harvesting's header and parts in its README)
- [x] T065 [P] Doc comments (FR-008, D0): `Identification` (StanForD's intent, the machine reference, `_`), `Metric`, `Stem`, `Log`, `Machine` say what their package's README says; the key members (`StemKey`, `LogKey`, `ObjectKey`, `SubObjectKey`) say why they are `int` (2026-12-10: done; `Stem`'s and `Log`'s class docs rewritten, `Log`'s still named the contract-based identifier; the key members on `ObjectDefinition` and `SubObject` too)
- [x] T066 Performance (R36, SC-005): T003's measurements again; per-stem time within the performance test's margin; recorded in research.md R36 (2026-12-10: done; median 196 µs per stem against 301 µs, counts and 35,605 distinct `Id`s unchanged, R36; `baseline.cs` points at Harvesting)
- [x] T067 Validate `quickstart.md` end to end (all 13 scenarios and the documentation check); tick `checklists/requirements.md`; spec status Implemented; #188's checklist synced; reminder: add `build-test (Forestry.StanForD.Harvesting)` to the main ruleset's required checks (2026-12-10: done; Harvesting 126 passed, 1 skipped (originals, `STANFORD_HPR_FOLDER`); scenarios 1-10 and 12 by the tests, 13 by R36, 11 by `KustoTests` with the real cluster left to T062; `dotnet pack` builds 1.0.0-beta.1; `dotnet-trace` not installed, the event tests cover scenario 6 and 8's warnings; documentation check passed; specs name no manufacturer for the machine-key finding (developer); the required check is the developer's to add)
- [x] T068 Pull request to `main` (the developer merges) (2026-12-10: merged via #202, branch deleted; 2026-12-11: T062's result through `stanford-003-t062`)

---

## Dependencies & Execution Order

- **Setup**: T001 first; T002, T004, T005 in parallel; T003 after T004 and before anything moves; T006 after T004
  and T005.
- **US1**: shells → gate → T011-T012 → T013 → T014 → T015 → T016; T017 and T018 alongside T016.
- **Tools**: after US1 (they live where US1 leaves Forestry.StanForD); shells → gate → T024-T026 in parallel → T027
  → T028.
- **US2**: after the tools. T037 → T038; T039, T040, T041 after T037; T042 after T027 and T041; T043 after T038 and
  T039; T044, T045 after T042; T046 last; T047, T048 alongside.
- **US3**: after US2 (it adds to `Machine`, `Stem`, `Log` and `DimensionPolicies.cs`, which US2 changes).
- **US4**: after US3 (the new columns are uploaded only once `Stem` and `Log` carry them).
- **Polish**: after US4.

## Parallel Opportunities

- T002-T005; each phase's shells (separate files); T024-T026; T047-T048; T063-T065.
- US4's shells (T055-T057) can be written during US2 or US3, since they touch only Forestry.ADX.StanForD's tests.

## Implementation Strategy

US1 alone gives Forestry.StanForD.Harvesting as a package with today's behaviour, a safe point to stop and review.
The tools then US2 make `Id` StanForD's, which is the feature; US3 adds the values the other interpretations need;
US4 keeps the ADX counts. Each phase ends green before the next starts.

## Notes

- `tasks.md` is the truth (G0); #188's checklist mirrors it.
- Never copy a real value into anything committed (S1); Skogforsk's e-mail summarised, no person named; the 2010
  introduction's PDF not committed.
