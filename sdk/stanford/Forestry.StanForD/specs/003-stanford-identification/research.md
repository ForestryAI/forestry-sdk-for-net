# Research: Forestry.StanForD.Harvesting, identified by StanForD's keys

Decisions for StanForD spec 003 (#188), numbered on from spec 002's R10-R22. Each: decision, rationale,
alternatives. Facts checked on 2026-12-08 against the code, the V4p1 schemas in `schemas/` and the masked samples are
marked **Checked**. Every decision is a proposal until the developer confirms it (C7).

## The layer underneath

What changes is easiest to see on one stem, today and after this spec. A stem's values come from three places in a
Harvesting document: the `Machine` around it, the `ObjectDefinition` its `ObjectKey` refers to, and the stem itself.
Deserialization materialises all three as telemetries, but only the stem (and its logs) is enumerated; the machine and
the definitions stay in the context so the policies can copy their values onto the stem.

```text
Harvesting document                         context-only telemetries        metric (enumerated)
───────────────────                         ────────────────────────        ───────────────────
<Machine>                                ─▶ Machine
  <MachineKey>4f6e…</MachineKey>              MachineKey      "4f6e…"   ──┐   (today: not read)
  <MachineUserID>H9</MachineUserID>           MachineUserID   "H9"      ──┼─▶ Stem
  <MachineOwnerID>77</MachineOwnerID>         MachineOwnerID  "77"      ──┤     Id  today "03687424-H9-619254"
  <ObjectDefinition>                     ─▶ ObjectDefinition              │         after "4f6e…_619254"
    <ObjectKey>3</ObjectKey>                  ObjectKey  3                │     MachineKey, MachineOwnerID (new)
    <ContractNumber>03687424</…>              ContractNumber "03687424" ──┤     MachineUserID, OperationalContractNumber
                                              Id "H9-3" (today; removed)  │     ObjectKey, StemKey, StemNumber, DBH, …
  <Stem><StemKey>619254</StemKey>…       ─▶ (the stem itself) ───────────┘
```

Worked example, one stem of contract 03687424 (masked values):

| Member | Today | After this spec | Set by |
|---|---|---|---|
| `Id` | `03687424-H9-619254` | `{MachineKey}_619254` | Harvesting's stem identification policy, with `Identification` (R25) |
| `MachineKey` | (not read) | the machine's key, as written | copied from `Machine` (R28) |
| `MachineOwnerID` | (not read) | the owner's id, as written | copied from `Machine` |
| `MachineUserID` | `H9` | `H9` | unchanged |
| `OperationalContractNumber` | `03687424` | `03687424` (empty, with a warning, if the object has none) | contract number policy (R29) |

The `Id` today depends on a value of the object (the contract) and a value set by the user of the data (the machine
user id); after, only on keys the machine sets.

## R23 - What moves to Forestry.StanForD.Harvesting, what stays

- **Decision**: Move everything only Harvesting documents use; keep what every StanForD production message shares.

  | Stays in Forestry.StanForD | Moves to Forestry.StanForD.Harvesting |
  |---|---|
  | `Dimensions/Machine.cs`, `ObjectDefinition.cs`, `SpeciesGroupDefinition.cs`, `ProductDefinition.cs`, `OperatorDefinition.cs` | `Metrics/Stem.cs`, `Metrics/Log.cs`, `HarvestedProductionHeader.cs` |
  | `Parts/DefinitionParts.cs` (sub-object, contact, classified product, destination, logging contractor) and `Policies/DefinitionPartPolicies.cs` | `Parts/StemMetricParts.cs`, `Parts/LogMeasurements.cs` and their policies (`StemMetricPolicies.cs`, `ConditionalMappingPolicies.cs`) |
  | `Policies/CommonDefinitionPolicy.cs`, `MachinePolicy`, the lookups of `Policies/Harvesting.cs` that read machines and definitions (made public, R24) | `Policies/IdentificationPolicies.cs` (stem and log), `DocumentPolicies.cs`, `DimensionPolicies.cs`, the header lookup |
  | `StanForDCategoryAttribute.cs`, `Converters/StanForDEnumConverter.cs` | `CuttingReason.cs`, `ProcessingCategory.cs`, `CoordinateReferenceSystem.cs` (used only by stems, logs and their parts) |
  | `Identification.cs` (rewritten, R25), new `Metric.cs` (R26), machine key and contract number policies (R28, R29), the diagnostics (R30) | `HarvestingOptions.cs` (`AddHarvesting`, both overloads, `UnmatchedOccurrence`) |

- **Namespace**: moved types take the package's name, `Forestry.StanForD.Harvesting`, as the other packages of the SDK
  do (one namespace per package); what stays keeps `Forestry.StanForD`.
- **Checked**: `CuttingReason`, `ProcessingCategory` and `CoordinateReferenceSystem` are used only by `Stem`, `Log`,
  `StemMetricParts.cs`, their policies and `HarvestingOptions.cs`; `StanForDCategoryAttribute` and the enum converter
  are generic StanForD tools, needed by Forwarding later.
- **Rationale**: US1, FR-010. Forwarding will reuse the machine, the definitions and their parts unchanged.
- **Confirmed** by the developer (2026-12-09).
- **Alternatives**: keeping the namespace `Forestry.StanForD` for moved types (no `using` change for clients) was
  rejected: a namespace spanning two packages hides which package a type comes from; nothing is released yet.

## R24 - The public surface a message package builds on

- **Decision**: Forestry.StanForD exposes what Harvesting (and Forwarding later) needs, and nothing message-specific:
  - `StanForDOptionsExtensions.AddStanForD(this DeserializeXmlOptions, Action<StanForDOptions>?)`: adds the machine,
    the common definitions and their parts, their policies (with the machine key and contract number policies), and
    the enum converter factory. `AddHarvesting` calls it, then adds its own telemetries and policies.
  - `StanForDContext`: the context lookups today in the internal `Harvesting` class that are not about Harvesting:
    the machine around a telemetry, its `MachineKey` (failing when missing, FR-006), its `MachineUserID`, the kept
    object a key refers to, and `RequireDefinition<TDefinition>`.
  - `Metric`, `Identification`, `StanForDOptions`, `PolicyReaction`.
  - Made public (found writing T007, 2026-12-09): `StanForDEnumConverter<TEnum>`, which Harvesting's
    `AddHarvesting<TOptions>` registers for its enums, and `StanForDCategoryAttribute.Members<TTelemetry>`, which its
    conditional mapping and stem metric policies read; both are generic StanForD tools Forwarding will need too.
- **Checked**: `Policies/Harvesting.cs` holds `MachineUserID`, `Contract`, `Stem`, `StemTelemetry`,
  `HarvestingCreationTime`, `Object` and `RequireDefinition`, all `internal`; Harvesting needs them from another
  assembly, and `InternalsVisibleTo` between shipping packages is not used anywhere in the SDK.
- **Rationale**: FR-010, FR-014; the shared registration keeps both packages' option defaults in one place each.
- **Alternatives**: `InternalsVisibleTo("Forestry.StanForD.Harvesting")`, rejected (a public package would then depend
  on another's internals); each message package registering the shared telemetries itself, rejected (copies drift).
- **Confirmed** by the developer (2026-12-09).

## R25 - The identification abstraction

- **Decision**: `Identification` becomes:

  ```csharp
  public static class Identification
  {
      public const char Delimiter = '_';
      public static string Create(string machineReference, params ReadOnlySpan<int> keys);
  }
  ```

  `Create` appends the keys to the machine reference with `_`, in order, invariant culture, in one allocation
  (`string.Create`); an empty machine reference fails (`ArgumentException`). It holds no message's keys (FR-014).
  The machine reference is the value an interpretation identifies the machine by: Harvesting passes `MachineKey`
  (StanForD's `Id`), as will papiNet's, which is keys only: machine, object and stem, a log adding its own (developer,
  2026-12-10, correcting 2026-12-08's `MachineUserID`); Forestry AI's passes `MachineUserID`.
- **Naming**: *machine reference* rather than *machine key*, since the value need not be StanForD's `MachineKey`;
  *Delimiter* rather than *Separator* (developer, 2026-12-08). .NET's own APIs say separator (`string.Join`,
  `string.Split`); delimiter is the term of CSV and of data formats, which is where an `Id` ends up. *Keys*, as
  StanForD names them: it identifies a metric by keys, which are numbers (developer, 2026-12-09, reverting a brief
  rename to *suffixes*). An interpretation appending other values adds its own overload in its own spec.
- **Type of the keys**: `int`, as the key members (`StemKey`, `LogKey`, `ObjectKey`, …), so nothing is converted
  between the document and the identification (developer, 2026-12-09). StanForD's `KeyType` is `xsd:unsignedLong`
  (`LogKey` is `xsd:positiveInteger`, unbounded), with no grounds given; a machine would have to pass 2.1 billion
  stems in its lifetime to leave `int`'s range.
  Taking `ulong` here was tried and dropped: the members would have to be converted with `checked`, which guards only
  the code that converts, not a developer who sets a key elsewhere; and widening the members changes every
  downstream column, where Kusto's `long` is signed anyway.
- **A key above `int`'s range**: fails as today, in Forestry.Serialization's conversion (`PropertyDefinition<T>
  .ReadAndSet`): "Member 'StemKey' at '…' of type '…' cannot be converted to Int32". A policy cannot add the reason:
  conversion runs before any policy's `Set`, and only failing fits (warn or ignore would leave a key that is not the
  document's, and `Id`s would collide). Converters are chosen by type, so an `int` converter adding the reason would
  also run on `StemNumber`, `SpeciesGroupKey` and every other `int`. The reason is therefore documented: the
  README's shortfalls (FR-024) and the key members' XML documentation. A converter per member
  (`ConverterAttribute<TConverter>`), which could fail with the reason, is a backlog item for Forestry.Serialization
  (#197), next to #196 (required members).
- **The delimiter against the schema** (2026-12-09): StanForD's `UserIDType` (`MachineUserID`, `ObjectUserID`,
  `SubObjectUserID`) is `RestrictedStringType`: no space at either end, no double space or line break, none of
  `% ? < > : " ' / \ | * +` (the prose leaves out `'`, which the pattern excludes). `_`, `-` and `.` are allowed.
  `MachineKey` and `MachineOwnerID` are `xsd:string` with no restriction. So a machine reference may hold `_`. It does
  no harm here: the keys are digits and each kind of `Id` has a fixed count of them (a stem's one, a log's two), so
  reading from the right always finds them; a stem's `Id` and a log's can read alike (`M_1_2`), but they are never
  compared. Taking an excluded character as the delimiter instead would bring back the encoding `_` avoids, as they
  are excluded for paths and URLs. Collisions come only with appended values that may hold `_`, the concern of the
  interpretation appending them.
- **Rationale**: FR-014, FR-002; `params ReadOnlySpan<int>` (C# 13) costs no array per stem (C5, SC-005).
- **Alternatives**: one overload per arity (today's shape), rejected: the arities are Harvesting's, and Forwarding's
  partial loads add another; a generic `params object[]`, rejected: an allocation and boxing per stem.
- **Confirmed** by the developer (2026-12-09).

## R26 - `Metric` and its required `Id`

- **Decision**: `public abstract class Metric : Telemetry { public required string Id { get; set; } }`, with `Stem` and
  `Log` extending it. The C# `required` modifier catches code that builds a metric by hand without an `Id` (tests,
  clients); at run time each identification policy sets `Id` and fails the document when it cannot (FR-016). When
  #196 (required members in Forestry.Serialization) lands, a `[Required]` on `Id` can replace that run-time check.
- **Checked**: Forestry.Serialization builds a telemetry with a compiled `Expression.New(constructor)`
  (`TypeDefinition.cs:142`), which C#'s `required` does not affect; its members come from `GetProperties(Instance |
  Public)` (`TypeDefinition.cs:201`), so an inherited `Id` is a member like any other. One test builds stems with an
  object initializer (`Forestry.ADX.StanForD/test/HarvestingUploadTests.cs`); it then sets `Id`.
- **Rationale**: answers the checklist's open question: `required` fits, because nothing in the SDK constructs
  telemetries with a `new()` constraint.
- **Alternatives**: a constructor taking `Id`, rejected: telemetries have a parameterless constructor so the
  deserializer can build them before their values are read; no modifier, only the run-time check, rejected: hand-built
  metrics would compile without an `Id`.
- **Confirmed** by the developer (2026-12-09).

## R27 - Common definitions lose their `Id`

- **Decision**: Remove `Id` from `ObjectDefinition`, `SpeciesGroupDefinition`, `ProductDefinition` and
  `OperatorDefinition`; `CommonDefinitionPolicy` keeps checking the key and keeping the definition, and no longer
  sets an identification nor needs the machine user id.
- **Checked**: no code reads a definition's `Id` outside `CommonDefinitionPolicy.cs:29` (Forestry.ADX.StanForD and
  the samples neither); `AddHarvesting` never enumerates definitions.
- **Rationale**: FR-003, FR-015, FR-017.
- **Confirmed** by the developer (2026-12-09).

## R28 - The machine key: read, required, checked

- **Decision**:
  - `Machine` gains `MachineKey` and `MachineOwnerID` (strings, as written); `Stem` and `Log` gain both as dimensions,
    copied by Harvesting's dimension policies (FR-001).
  - **Required** (FR-006): `StanForDContext.MachineKey` fails a stem or log when the machine around it has no key or
    an empty one, naming the stem or log and the missing key, as `MachineUserID` does today.
  - **GUID check** (FR-018): a member policy on `Machine.MachineKey`, overriding `Set`: when the document sets the
    key, `Guid.TryParse` checks it; a key that does not parse reacts as `StanForDOptions.MachineKeyNotGuid` says:
    `Fail` throws `InvalidDataException` naming the machine (its `MachineUserID` when read, otherwise "the machine")
    and "not a GUID"; `Warn` writes the diagnostic event (R30); `Ignore` does nothing. The value is set as written in
    every case.
  - Defaults: `StanForDOptions.MachineKeyNotGuid = PolicyReaction.Fail`; `HarvestingOptions.MachineKeyNotGuid =
    PolicyReaction.Ignore`, passed on by `AddHarvesting`.
- **Checked**: `MachinePolicy.Complete` runs when `</Machine>` ends, after every stem (the machine stays open around
  them), so a check there would come too late to fail before the stems are enumerated; `EnumerationPolicy.Set` is
  called when the member is read (`EnumerationPolicy.cs:66`). Schema: `MachineKey`, `MachineUserID` and
  `MachineOwnerID` have no `minOccurs`, so all three are required by `StanForD2010CommonDefinitions_V4p1.xsd`.
- **Finding**: the spec's edge case first called `MachineOwnerID` optional; the schema requires it. Reworded
  (developer, 2026-12-08) to "required by StanForD's schema, but not checked": an empty member, nothing fails, since a
  missing owner id never stops identification.
- **`MachineUserID`** stays required, as today: the schema requires it, Forestry.ADX.StanForD names blobs after it,
  and the Forestry AI interpretation needs it; its form stays unchecked (FR-020).
- **Rationale**: one check per machine and document (the machine is read once), before any stem is enumerated (C5).
- **Alternatives**: checking in the stem identification policy (once per stem: the warning would repeat for every
  stem unless the policy remembered the machine, state that S0/C5 allow but that the `Set` hook avoids).
- **Confirmed** by the developer (2026-12-09).

## R29 - The contract number policy

- **Decision**: An `ObjectDefinitionPolicy` chained after `CommonDefinitionPolicy<ObjectDefinition>`: when an object
  completes without a contract number, it reacts as `StanForDOptions.ContractNumberMissing` says: `Fail` throws,
  naming the object key; `Warn` writes the diagnostic event once (an object completes once per document); `Ignore`
  does nothing. Default `Warn` in both `StanForDOptions` and `HarvestingOptions`. `StanForDContext.Object` no longer
  throws for a missing contract; Harvesting's identification policies copy an empty `OperationalContractNumber`.
- **Checked**: `ObjectDefinition/ContractNumber` has `minOccurs="0"` and type `ContractNumberType` (an `xsd:string`
  with a `ContractCategory` attribute); `Harvesting.Contract` throws today (`Harvesting.cs:43`) only because `Id`
  holds the contract.
- **Rationale**: FR-022; once per object, not per stem, keeps a warning readable.
- **Confirmed** by the developer (2026-12-09).

## R30 - Diagnostics: an `EventSource`

- **Decision**: An internal `StanForDEventSource : EventSource`, named `Forestry-StanForD`, with warning-level events
  `MachineKeyNotGuid(string machine)` and `ContractNumberMissing(string machine, int objectKey)`. The event carries
  the machine's `MachineUserID` and, for a contract, the object key: never the machine key, the contract or any other
  value of the document (FR-019). The README names the source and its events, and shows listening with an
  `EventListener` or `dotnet-trace`; a client's logging can forward the events (as `Microsoft.Extensions.Azure` does
  for the Azure SDK).
- **Rationale**: FR-019 and the spec's assumption: the Azure SDK for .NET writes its library events to `EventSource`s
  (`Azure-Core` and one per client library) and leaves logging to the client, which listens with
  `AzureEventSourceListener` or forwards to `ILogger`; `EventSource` is in the base class library, so no dependency is
  added (A1). Names follow the Azure SDK's `Company-Product` form. These are the StanForD packages' first
  diagnostics: the source is in Forestry.StanForD, so Harvesting and Forwarding write to one source.
- **Name confirmed** by the developer (2026-12-08): `Forestry-StanForD`.
- **Checked while implementing** (2026-12-09, T026): System.ClientModel 1.17.0 writes to `ClientModelEventSource`,
  named `System.ClientModel` after its assembly, and its `ClientLoggingOptions` (`EnableLogging`,
  `EnableMessageLogging`, `EnableMessageContentLogging`) govern the pipeline's HTTP message logging, a client
  pipeline concern rather than a parsing one. Neither changes the mechanism; the name stays `Forestry-StanForD`, as
  confirmed, in the Azure SDK's `Company-Product` form rather than System.ClientModel's assembly name.
- **Alternatives**: `ILogger` from `Microsoft.Extensions.Logging.Abstractions`, rejected: a third-party dependency
  (A1) and a logging framework in a parsing library; `DiagnosticSource`/`ActivitySource`, rejected: for tracing
  operations, not warnings; a callback in the options, rejected: not discoverable by standard tools.
- **Confirmed** by the developer (2026-12-09).

## R31 - The `PolicyReaction` setting

- **Decision**: `public enum PolicyReaction { Fail, Warn, Ignore }` in Forestry.StanForD; `StanForDOptions` holds
  `MachineKeyNotGuid` (default `Fail`) and `ContractNumberMissing` (default `Warn`); `HarvestingOptions` holds the same
  two properties with Harvesting's defaults (`Ignore`, `Warn`), next to `Unmatched`.
- **Naming**: *PolicyReaction* rather than *Reaction* (developer, 2026-12-09): every reaction so far is read by a
  policy (the machine key's `Set` hook, R28; `ObjectDefinitionPolicy`, R29), so the name says where it applies.
- **Rationale**: FR-018, FR-022. `UnmatchedOccurrence` (`Fail`, `Ignore`) stays as it is: conditional mapping has no
  warning yet, and S0 says unmatched content is ignored or fails.
- **Alternatives**: widening `UnmatchedOccurrence` with `Warn`, rejected for this spec (another meaning, another
  spec); a `bool` per check, rejected: three outcomes.
- **Confirmed** by the developer (2026-12-09).

## R32 - Forestry.ADX.StanForD: functions, columns, contract

- **Decision**:
  - The `Stems` and `Logs` external tables gain `MachineKey:string` and `MachineOwnerID:string` (what is uploaded,
    checked by `KustoTests`).
  - `UniqueStems()` groups by `Contract, MachineUserID, StemKey, StemNumber, DBH, SpeciesGroupKey`; `UniqueLogs()` by
    `Contract, MachineUserID, StemKey, LogKey, StemNumber, MachineLength, MachineDiameterButtOverBark,
    MachineDiameterTopOverBark`: today's `Id` parts as named columns, so the counts are unchanged (FR-009, SC-004).
    Their comments say this is the Forestry AI interpretation, not StanForD's `Id`.
  - `HarvestingBlobDefinition` fails a stem or log with an empty `OperationalContractNumber`, naming it and saying
    the blob partitions and the Forestry AI interpretation need a contract (FR-022).
  - `HarvestingBlobDefinition` also fails a stem or log whose contract holds anything but digits (0-9), naming it
    and saying the contract must be digits. Nothing is encoded: the `contract=` segment is the contract as written,
    and the `Contract` partition column always equals `OperationalContractNumber` (FR-023, decided by the developer
    2026-12-08).
  - The file name's machine part stays as today (`MachineName.ToBlobName`: marks removed, other characters `-`; the
    telemetries keep the real name).
- **Checked**: `MachineUserID` needs no encoding anyway, since the schema forbids `/`, `\`, `%` and the other path
  characters in it; the day comes from a date format. Every contract in the samples is digits.
- **Rationale**: StanForD does not define the contract number's form (FR-024); Forestry.ADX.StanForD serves the
  Swedish market, where contract numbers are digits, and a value that is the same in the path, the partition column
  and the telemetry keeps queries simple.
- **Alternatives**: percent-encoding the contract (`Uri.EscapeDataString`), rejected by the developer: the partition
  column would then differ from the contract for some values; hashing, rejected: unreadable partitions.
- **Confirmed** by the developer (2026-12-09).

## R33 - The constitution, 2.0.0

- **Decision**: One MAJOR amendment (FR-011, FR-013, FR-015, FR-017), since C1 is redefined (G1); a major change is
  acceptable for every package until its first publish to NuGet (developer, 2026-12-09):
  - **Scope**: the packages `Forestry.StanForD` and `Forestry.StanForD.Harvesting` in `sdk/stanford/`.
  - **C1**: "Every metric identified": every type extending `Metric` carries an identification, its machine key plus
    the keys making it unique within the machine; context-only telemetries carry none.
  - **A1**: Forestry.StanForD references `Forestry.Serialization` and `Forestry.Serialization.Xml`;
    Forestry.StanForD.Harvesting references Forestry.StanForD (and through it the same); no third-party packages.
  - **Definitions**: *Telemetry type* says the term is mechanical (deserialization materialises only telemetries);
    new *Metric* and *Context-only telemetry*; *Key*: "the machine key is meant as a GUID"; *Identification*: StanForD's
    intent, constructed per message package.
- **Rationale**: one silo, one constitution (spec Assumptions).
- **Confirmed** by the developer (2026-12-09).

## R34 - Projects, solutions and CI

- **Decision**:

  ```text
  sdk/stanford/Forestry.StanForD.Harvesting/
  ├── README.md                      rewritten from the goals (FR-018, FR-020 to FR-022)
  ├── CHANGELOG.md
  ├── Directory.Build.props          as Forestry.StanForD's (shipping library)
  ├── Forestry.StanForD.Harvesting.slnx
  ├── src/Forestry.StanForD.Harvesting.csproj
  └── test/Forestry.StanForD.Harvesting.Tests.csproj (+ .runsettings)
  ```

  `ci.yml` gains one `build-test` entry for Forestry.StanForD.Harvesting. Neither StanForD package is in the `pack`
  matrix today, so "pack like Forestry.StanForD" (FR-012) means not packed yet; `dotnet pack` must still succeed
  locally. The samples' and Forestry.ADX.StanForD's projects reference Forestry.StanForD.Harvesting.
- **Checked**: `ci.yml` lists Forestry.StanForD in `build-test` only (no `pack`, no `performance` entry).
- **Rationale**: FR-012.
- **Confirmed** by the developer (2026-12-09).

## R35 - Tests: which move, which are new

- **Decision**: Tests follow their subject. Moving to `Forestry.StanForD.Harvesting.Tests`: `ConditionalMappingTests`,
  `DimensionTests`, `DocumentTests`, `EndToEndTests`, `IdentificationTests` (rewritten), `MaskedSamplesTests`,
  `ObservingSamplesTests`, `RealDocuments*`, `RoundTripTests`, `StemMetricTests`, `TelemetryShapeTests`, with the
  `StanForDEnumTests` (found writing T007: it tests Harvesting's enums through `AddHarvesting`), with the fixtures and
  Harvesting fragments. Staying in `Forestry.StanForD.Tests`: new tests for
  `Identification.Create`, `Metric`, the machine key policy (three reactions), the contract number policy (three
  reactions) and the event source (an `EventListener` sees the events and their payloads). A Forestry.StanForD test
  reads a minimal machine-and-object fragment with `AddStanForD` alone.
- **Rationale**: C6 (a shell per assertion row before code), A4.
- **Confirmed** by the developer (2026-12-09).

## R36 - Performance (SC-005)

- **Decision**: Measure with Forestry.ADX.StanForD's `PerformanceTests` (it deserializes the masked Harvesting
  samples end to end) before and after, and with the Harvesting sample's run time over all local documents. The
  per-stem work changes from three strings formatted with interpolation to one `string.Create`, and gains two
  member copies; no state grows with stems (C5).
- **Checked**: Forestry.StanForD's own tests have no `Category=Performance` test today, and CI has no performance
  entry for it.
- **Finding** (T003, 2026-12-09): Forestry.ADX.StanForD's `PerformanceTests` measures memory per upload (ten times the
  stems take less than one more block), not time, so it checks C5 but cannot show SC-005. Time per stem is measured
  instead by `baseline.cs` in this folder (a .NET file-based app): every local masked Harvesting document is read into
  memory, deserialized twice to warm up, then five times timed.
- **Baseline** (T003, 2026-12-09, before anything moved; Release, this developer machine): 246 documents, 90,374 stems
  (35,605 distinct), 246,544 logs; deserialization 294-310 µs per stem over five runs, median 301 µs (an earlier run
  the same day: 263-359 µs, median 297 µs). Runs vary by about 5-20 %, so SC-005's margin is read as the median
  after the change within 10 % of 301 µs, measured on the same machine. Committed samples' counts:
  `Forestry.StanForD.Harvesting/test/Fixtures/SampleCounts.cs`.
- **After** (T066, 2026-12-10, every story in; Release, the same machine, `baseline.cs` now on
  Forestry.StanForD.Harvesting): the same 246 documents, 90,374 stems (35,605 distinct `Id`s, as before the change),
  246,544 logs, and the committed samples' counts unchanged; 184-244 µs per stem over five runs, median 196 µs, about
  a third below the baseline's 301 µs and well inside SC-005's 10 %. Not read as a gain the change made: one
  `string.Create` instead of three interpolations is small, and the machine's load differs between days. The
  file-based app warns of `Microsoft.DotNet.ILCompiler` 10.0.7 (NU1903, a known vulnerability), which the SDK update
  to 10.0.404 will replace; nothing shipped uses it.
- **Alternatives**: adding a performance test to Forestry.StanForD.Harvesting, possible in tasks if the developer
  wants the gate inside the silo (A4 says slow tests gate each user story).
- **Confirmed** by the developer (2026-12-09).

## R37 - The attachment center's coordinates on the stem

- **Decision**: `Stem` gains `AttachmentCenterLatitude`, `AttachmentCenterLongitude` and `AttachmentCenterAltitude`
  (`decimal`), each with `[StanForDCategory("StemCoordinates/…", "receiverPosition", "Crane tip position when felling
  the tree", "Attachment center")]`; the existing `StemCoordinates`, `Latitude` and `Longitude` policies set them, signed
  by category as the base machine's, since they read their members from the attribute (`StanForDCategoryAttribute.
  Members<Stem>`). Forestry.ADX.StanForD's `Stems` gains the three columns as `real`, as `BaseMachine*` are (FR-025).
- **Naming**: after V4p1's `ReceiverPositionType` value "Attachment center": "central position of attachment which
  represents the center of the object held by attachment (e.g. radial mid point of standing tree)", the tree's own
  position. "Crane tip" is the older wording of the same position.
- **Checked** (2026-12-09): the local masked samples are StanForD 2010 versions 3.1-3.5 and write `receiverPosition`
  "Base machine position" (99,964 coordinate sets) and "Crane tip position when felling the tree" (89,491), for 90,374
  stems; V4p1's `ReceiverPositionType` holds "Base machine", "Attachment center", "Product position" and "Other". The
  repository has no version 3 schema, so the version 3 value is checked against the samples, not a schema (A2). The
  masking moves every `StemCoordinates`, whatever its receiver position (`samples/stanford/masking/src/rules.json`), so
  the samples' crane-tip positions are masked like the base machine's (S1).
- **Rationale**: FR-025; the tree's position is a strong value for telling copies of one stem from other stems (beside
  stem number, DBH and species group), for the Identity Observer's interpretations (#191), and a dimension of its own
  (where on the object a tree stood). StanForD's `Id` stays the keys.
- **Alternatives**: `CraneTip*`, rejected: V4's name is the schema's (A2), and the older value maps to it; "Product
  position" and "Other", left out: a log's or an unstandardised position, not the tree's.
- **Confirmed** by the developer (2026-12-09).

## R38 - How copies of stems are removed in practice

- **Finding** (developer, 2026-12-10): the industry's reporting removes copies before anything else reads a stem, by
  keys only, in four steps:
  1. A document whose file name the sender has sent before is a copy as a whole.
  2. So is a document reporting work already reported in the other StanForD schema (classic against 2010).
  3. The stems are grouped by `MachineKey` + `ObjectKey`, and each group merged into a saved index for that pair: the
     stem keys, each with the document it first came in. A key already in the index is not added again, so the first
     document wins.
  4. The document is then cut to the stems the index gives it; a stem's logs go with it, and logs are not indexed.
- **Keys as written**: the keys are compared as text and never parsed, so a `MachineKey` that is not a GUID
  identifies as well as one that is (supports `MachineKeyNotGuid = Ignore`, R31). The document's creation time plays
  no part: it identifies a document, never a stem (corrects papiNet's row in `data-model.md`, 2026-12-10).
- **`ObjectKey` in the key**: StanForD makes a stem key unique within its machine, so its `Id` (`MachineKey_StemKey`)
  leaves the object out. The practice keeps it, so a stem key reused in another object (after a control system is
  reset, say) stays two stems there, while it would collide in `Id`. Not changed: `Id` expresses StanForD (S0); an
  interpretation needing the object appends it.
- **First seen wins**: a later copy is dropped without comparing its measurements, unlike Forestry AI's
  interpretation, which checks copies by stem number and measurements (US3).
- **For the Identity Observer** (#191, Forestry.ADX): an interpretation like this keeps its manifest the same way,
  one entry per machine and object holding the stem keys and the document each first came in.
