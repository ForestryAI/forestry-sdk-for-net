# Feature Specification: Forestry.StanForD.Harvesting, identified by StanForD's keys

**Feature Branch**: `stanford-003-identification`

**Created**: 2026-12-07

**Status**: Implemented (2026-12-10; the real cluster's counts, T062, still to run)

**Issue**: #188 is this spec's feature.

**Input**: User description: "#188 with identification being updated in Forestry StanForD (Stem and Log). Forestry
StanForD expresses the intent of StanForD, even how the string Id property is constructed, as Skogforsk stipulates,
since they are responsible for the standard. So the identification section is kept but rewritten. Then any missing
dimensions to create an identification for papiNet or Forestry AI are added. Identification itself (manifest,
de-duplication) is done later in Forestry.ADX, by an Identity Observer before the Telemetry Block Observer, configured
with papiNet's and Forestry AI's interpretations of StanForD."

## Context

A stem should reach the data once, but duplicates are possible: abnormal, yet a harvester can send a stem again in a
later document, or a document can be sent twice. A stem must therefore be recognised so that a duplicate is counted
once. Today `Id` is built from the operational contract number, the machine's user id and the stem key: a choice of
this SDK, not of StanForD. StanForD, developed by Skogforsk, names the keys itself: a stem is unique by its machine's
`MachineKey` and its `StemKey`; a log by those and its `LogKey` (the introduction to StanForD 2010: machine × stem ×
log). The constitution (C1) already asks for "machine key plus the keys making the telemetry unique", but
`MachineKey` is not even read.

This spec makes Forestry.StanForD say what StanForD says: `Id` is StanForD's keys and nothing else, and every value
another interpretation needs is on the stem and log as a dimension. Deciding which copies are the same, and what to do
with them, is not this package's work: it is done later in Forestry.ADX, by an observer before the blocks are written,
configured with one of three interpretations:

| Interpretation | Identifies a stem by | Where it is implemented |
|---|---|---|
| StanForD (Skogforsk) | `MachineKey` + `StemKey` | this spec: `Id` |
| papiNet (use case 05, StanForD → papiNet) | keys only: `MachineKey` + `ObjectKey` + `StemKey`; a log adds `LogKey` (developer, 2026-12-10). The document's creation date identifies the document, never a stem | later, Forestry.ADX.StanForD |
| Forestry AI | contract number + `MachineUserID` + `StemKey`, checked by stem number, DBH and species group | later, Forestry.ADX.StanForD (today's `UniqueStems()`) |

**Actors in this spec**:
- **Data engineer**: reads stems and logs into a store and needs to know which values identify a stem, by whose
  rules.
- **Identity Observer** (later, Forestry.ADX): needs every interpretation's values on each stem and log, without
  reading the document again.
- **Skogforsk**: owns StanForD; answered by e-mail on 2026-12-08 that the machine key is expected to be a GUID and
  that, as far as it knows, manufacturers implement it well; has been sent links to the masked samples, and its view
  on them is awaited. The developer has since written to Skogforsk again, pointing out where its documentation falls
  short (FR-024).

**Driving needs** (developer, 2026-12-07): identification and de-duplication are "pretty important"; the package
expresses StanForD's intent; identification is keys only, and everything other identifiers need is a dimension; the
stems and logs move to Forestry.StanForD.Harvesting. Corrected 2026-12-08: Forestry.StanForD expresses StanForD's
intent to identify metrics and offers the abstraction that constructs an identification; each message package, here
Forestry.StanForD.Harvesting, constructs its own metrics' `Id`s with it; only metrics carry an `Id`.

## Clarifications

### Session 2026-12-07

- Q: Which keys make `Id`, and how are they joined? → A: StanForD names only the machine and stem keys for a stem; a log
  adds its log key (machine × stem × log in the introduction to StanForD 2010). The keys are joined by `_` (changed
  from `#` 2026-12-08, see Assumptions): `{MachineKey}_{StemKey}`, `{MachineKey}_{StemKey}_{LogKey}`. `ObjectKey` is
  not part of `Id`; it stays a dimension.
- Q: What does a log carry for other interpretations? → A: Identification is just keys. Everything another
  identification needs is a dimension, on the stem or log where it belongs.
- Q: Is moving the stems and logs to Forestry.StanForD.Harvesting its own spec, or part of this one? → A: Part of this
  one (US1).

### Session 2026-12-08

- Q: Does Forestry.StanForD construct the stems' and logs' `Id`, as the Input says? → A: No. Forestry.StanForD only
  expresses StanForD's intent: a metric is identified by its machine's `MachineKey` plus the keys making it unique
  within that machine (sub-keys, such as a log's, within their parent). Constructing `Id` for Harvesting documents is
  Forestry.StanForD.Harvesting's (FR-002); Forwarding will construct its loads' the same way.
- Q: Where is the construction itself? → A: An abstraction in Forestry.StanForD constructs an identification from a
  machine reference and the keys appended to it (FR-014); every message package uses it, so all `Id`s are built
  alike. The machine reference is whatever value an interpretation identifies the machine by: `MachineKey` in
  StanForD's and papiNet's, `MachineUserID` in Forestry AI's (developer, 2026-12-08; papiNet's corrected 2026-12-10:
  only keys). The parameter is named *keys*, as StanForD
  identifies a metric by keys, which are numbers. The keys are `int`, as the key members are (developer,
  2026-12-09).
- Q: StanForD's `KeyType` is `xsd:unsignedLong` (`LogKey` is even `xsd:positiveInteger`, with no upper bound); why
  are keys `int`? → A: A machine would have to pass 2.1 billion stems (`int`'s range) in its lifetime, which is far
  beyond any machine, and a log's key is reset for each stem; StanForD gives no grounds for either type. Keys stay `int` from the document to the identification, so nothing is converted. A key above
  `int`'s range fails the document, naming the member and where it is; the reason is documented, not raised by a
  check, since Forestry.Serialization converts by type, before any policy sees the value. A converter per member,
  which could say why in the error, is a backlog item for Forestry.Serialization (#197) (developer, 2026-12-09).
- Q: Is `_` safe as the delimiter, when StanForD's schema does not forbid it in user ids? → A: For StanForD's `Id`,
  yes. The schema's `UserIDType` (`MachineUserID`, `ObjectUserID`) excludes spaces at either end, double spaces, line
  breaks and `% ? < > : " ' / \ | * +`, but not `_`; `MachineKey` and `MachineOwnerID` are plain strings with no
  restriction at all. A machine reference holding `_` still cannot make two `Id`s of one kind collide, since the keys
  after it are digits and each kind of `Id` has a fixed number of them (one for a stem, two for a log). The excluded
  characters are no way out either: they are excluded because paths and URLs need them encoded, which `_` avoids.
  An interpretation appending values other than keys, which may hold `_`, must settle its collisions
  in its own spec (developer, 2026-12-09).
- Q: Do the common definitions (object, species group, product, operator) keep an `Id`? → A: No. They are dimensions
  from instructions, not metrics; the packages of Forestry AI write only metrics to big data, so only metrics are
  identified (FR-003). Nothing downstream reads a definition's `Id` today.
- Q: How does a metric differ from the other classes extending `Telemetry`? → A: Forestry.StanForD introduces an
  abstract base class `Metric`, extending `Telemetry`, with a required `Id` (FR-016); `Stem` and `Log` extend it.
  Everything else extends `Telemetry` directly (`Machine`, the definitions and their parts) for a mechanical reason:
  deserialization materialises only telemetries, also context-only entities, which provide dimensions to the
  telemetries enumerated (FR-017).
- Q: Is the machine key checked to be a GUID? → A: Forestry.StanForD holds a machine key policy expressing StanForD:
  the key is mandatory and a GUID, checked by parsing, never changed. Whether a key that is not a GUID fails, warns or
  is ignored is a setting; the policy's own default is to fail, while Forestry.StanForD.Harvesting defaults it to
  ignore and says why: the samples, taken directly from the machines, show control systems writing keys that are not
  GUIDs (seven of eight harvesters), whatever StanForD expects. `MachineKey` stays a
  string (FR-018). A warning is a diagnostic event through .NET's built-in diagnostics, so a client's logging can
  react to it, as the Azure SDK for .NET does (FR-019).
- Q: What did Skogforsk answer? → A: By e-mail, 2026-12-08: the machine key is expected to be a GUID, as the
  introduction to StanForD 2010 says; as far as Skogforsk knows, manufacturers implement it well, and all followed it in
  its Virkesvärdestest 2025; a key that is not a GUID might come from a database replacing it with a running number. The
  samples were taken directly from the machines, so that does not explain them: in the committed samples every machine
  running one manufacturer's control systems writes 18 digits, while other manufacturers' write GUIDs. StanForD and
  Skogforsk place the key with the machine manufacturer ("hard coded by the manufacturer"), but the samples point to the
  control system instead: one manufacturer's machines write 18 digits under two of its control systems, and a
  forwarder of the same manufacturer under another application 7 characters. Skogforsk has been sent links to the masked samples. The spec keeps StanForD's rule
  (fail by default) and Harvesting's default (ignore) (FR-018).
- Q: Is the machine user id checked to be a number? → A: No. User ids are set by the user of the data and StanForD
  gives them no form; `MachineUserID` and the other user ids stay strings on the metrics, unchecked (FR-020).
- Q: Is the creation time checked to be neither too old nor in the future? → A: No. StanForD's schema requires
  `HarvestedProductionHeader/CreationDate` (no `minOccurs`, so 1), and the package already fails without it; but an
  edited document is rerun with its original creation date (StanForD records the edit in `ModificationDate`), so an
  age limit would reject it, and a document's age is not this package's concern (FR-021).
- Q: Is the contract number checked to be digits and not empty? → A: Not for digits: StanForD's `ContractNumberType`
  is a string. For presence, a contract number policy with a setting: fail, warn or ignore, warn by default (FR-022).
  StanForD is a global specification and `ObjectDefinition/ContractNumber` is optional (`minOccurs="0"`): an
  operational contract may be neither required nor used by the processes around a machine. In the Swedish market,
  where StanForD originates, it is. Today's `Id` no longer holds it, so a missing contract does not stop
  identification.
- Q: Does Forestry.ADX.StanForD keep the contract in its blob partitions? → A: Yes, as a required partition (option
  (a)): its external tables partition by day and contract in one fixed layout, and making the partitions
  configurable would multiply the Kusto setup (tables and functions per layout). A stem or log without a contract
  fails there (FR-022). Allowing an empty contract partition (option (b)) stays possible later without changing the
  layout, if a client outside the Swedish market needs it.
- Q: Is the contract number encoded before it becomes a path segment? → A: No: Forestry.ADX.StanForD holds the contract
  to digits only and fails a stem or log whose contract holds anything else, so no value in a partition, path or file
  name needs encoding, and the `Contract` partition column always equals the contract (FR-023). Forestry.StanForD and
  Forestry.StanForD.Harvesting keep it a string, as StanForD defines it (FR-021). StanForD's documentation says
  nothing of the contract number's form, which the READMEs point out (FR-024).

### Session 2026-12-09

- Q: Can the stem carry the crane tip's position, a value apart from identification? → A: Yes (developer, 2026-12-09).
  A stem's `StemCoordinates` come per receiver position; today only the base machine's are kept and the others
  ignored. The tree's own position, where the crane tip (the attachment) held it when felling, becomes
  `AttachmentCenterLatitude`, `AttachmentCenterLongitude` and `AttachmentCenterAltitude` (FR-025): a dimension that
  every interpretation may use to check that two copies are the same stem, and a candidate for the Identity
  Observer's interpretations; StanForD's `Id` stays the keys. The names follow the V4p1 schema's "Attachment center";
  the samples, StanForD 2010 versions 3.1-3.5, write "Crane tip position when felling the tree", so both values map to
  the members. In the local masked samples 89,491 crane-tip coordinate sets sit beside 99,964 of the base machine, for
  90,374 stems.

## What exists today

- **`Identification`** formats `Id`: a stem `{operational contract number}-{machine user id}-{stem key}`, a log adds
  `-{log key}`, a common definition `{machine user id}-{key}`. Set by `StemIdentificationPolicy` and
  `LogIdentificationPolicy`.
- **`MachineKey` and `MachineOwnerID` are not read.** The README calls `MachineKey` "meant as a GUID, but machines
  write other values" and says StanForD tells users of the data to identify a machine by `MachineUserID`.
- **The masked samples** (all Harvesting documents of 8 contracts, local; the smallest per contract committed): 246
  documents, 8 machines, each with one `MachineKey` in all its documents: one GUID (36 characters), seven of 18 digits.
  The documents were taken directly from the machines; the masking keeps a key's form (a GUID becomes another GUID,
  digits other digits). In the committed samples, the 18-digit keys come from two control systems of one manufacturer,
  the GUID from another manufacturer's; of the forwarders, a third manufacturer's writes a GUID, one forwarder of the
  first manufacturer 18 digits, another of it under another application 7 characters, and others 7 or 39 characters. So the key's
  form follows the control system, not the manufacturer, as StanForD's "hard coded by the manufacturer" would suggest; a
  few machines only, so a finding of these samples, not of the market. `MachineKey` + `StemKey` gives 35,605 stems, and
  no such pair appears under two objects or contracts, the same count as contract + `MachineUserID` + `StemKey`. The
  samples cannot tell the two apart. All 8 committed Harvesting samples hold a `MachineOwnerID`.
- **Downstream**: Forestry.ADX.StanForD's `UniqueStems()` and `UniqueLogs()` group by `Id` (spec 002 of Forestry.ADX).
- **Forestry.StanForD.Harvesting** exists only as a README of goals (`sdk/stanford/Forestry.StanForD.Harvesting/`):
  the `Stem` and `Log` telemetries, the Harvesting header, their deserialization policies, `AddHarvesting` and
  `HarvestingOptions` move there; the dimensions shared by StanForD's production messages (machine, object, species
  group, product, operator) stay in Forestry.StanForD. Two of its goals no longer hold: validating that the machine
  key is a GUID (seven of eight sample machines would fail) and "each document repeats the previous document's last
  stem" (61% of the samples' stems are repeats).
- **Users of the package today**: Forestry.ADX.StanForD (source and tests), the Harvesting sample and the masking
  tests in `samples/stanford/`.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Harvesting in a package of its own (Priority: P1)

A client wanting Harvesting adds Forestry.StanForD.Harvesting. It holds what is particular to Harvesting; what all of
StanForD's production messages share stays in Forestry.StanForD, which Forwarding can later build on.

**Why this priority**: The identification below lands on the stems and logs, so they move first, in the same change.

**Independent Test**: The masked samples deserialize to the same stems and logs, member by member (apart from US2's and
US3's changes), through Forestry.StanForD.Harvesting; Forestry.StanForD holds no stem, log or Harvesting policy.

**Acceptance Scenarios**:

1. **Given** Forestry.StanForD.Harvesting and its `AddHarvesting`, **When** a masked Harvesting sample is deserialized,
   **Then** it gives the same stems and logs as before the move, apart from `Id` and the new members.
2. **Given** Forestry.StanForD, **When** its contents are listed, **Then** it holds the shared dimensions, their
   policies, `Metric` (FR-016), the identification abstraction (FR-014) and the machine key policy (FR-018), and no
   stem, log, Harvesting header, Harvesting or identification policy, or `AddHarvesting`.
3. **Given** Forestry.ADX.StanForD, the Harvesting sample and the masking tests, **When** built and tested, **Then**
   they use Forestry.StanForD.Harvesting and pass.
4. **Given** the READMEs of both packages, **When** read, **Then** each says what it holds, and the Harvesting README's
   goals no longer contradict the samples or StanForD's schema (GUID validation, repeats, creation time limits,
   contract digits; FR-020 to FR-022).

---

### User Story 2 - Id is StanForD's keys (Priority: P1)

A data engineer reads a Harvesting document. Every stem's `Id` is its machine's `MachineKey` and its `StemKey`, and
every log's adds its `LogKey`, constructed by Forestry.StanForD.Harvesting with Forestry.StanForD's abstraction. The
README and the doc comments say these are StanForD's keys, cite Skogforsk's published schema for why, and say what is
not known.

**Why this priority**: It is the feature: the package states StanForD's identification, not the SDK's own.

**Independent Test**: Deserialize two documents of one machine that repeat a stem; the copies have the same `Id`, made
of the keys; a stem of another machine with the same stem key has another `Id`.

**Acceptance Scenarios**:

1. **Given** a Harvesting document, **When** deserialized, **Then** every stem's `Id` is `{MachineKey}_{StemKey}` and
   every log's `{MachineKey}_{StemKey}_{LogKey}`.
2. **Given** two documents of one machine repeating a stem, **When** deserialized, **Then** both copies have the same
   `Id`.
3. **Given** two machines with different `MachineKey`s and equal stem keys, **When** deserialized, **Then** their
   stems' `Id`s differ (C1).
4. **Given** a machine whose `MachineKey` is a GUID and one whose is 18 digits, **When** deserialized, **Then** both are
   used as written, never changed (S0); with Forestry.StanForD.Harvesting's defaults neither is rejected for its form
   (FR-018).
5. **Given** the README, **When** read, **Then** it says `Id` is StanForD's identification, cites Skogforsk's schema
   text, names the limits (FR-007) and gives Skogforsk's answer beside what the samples show.

---

### User Story 3 - Every interpretation's values as dimensions (Priority: P1)

The Identity Observer, configured with papiNet's or Forestry AI's interpretation, identifies a stem or log from its
members alone, without the document.

**Why this priority**: Without the values, the other interpretations cannot be implemented in Forestry.ADX.

**Independent Test**: For each interpretation in the Context table, every value it names is a member of the stem or
log it identifies, set from the document.

**Acceptance Scenarios**:

1. **Given** a stem, **When** deserialized, **Then** it carries `MachineKey`, `MachineOwnerID`, `MachineUserID`,
   `StemKey`, `ObjectKey`, `OperationalContractNumber`, the document's creation time, the stem number, DBH and species
   group.
2. **Given** a log, **When** deserialized, **Then** it carries `MachineKey`, `MachineOwnerID`, `MachineUserID`, its
   stem's `StemKey`, its `LogKey`, `OperationalContractNumber`, the document's creation time and the values its own
   copies are checked by (stem number, length, butt and top diameter over bark).
3. **Given** the `Machine` telemetry, **When** deserialized, **Then** it carries `MachineKey` and `MachineOwnerID`.
4. **Given** a stem with coordinates of the crane tip when felling (`receiverPosition` "Crane tip position when
   felling the tree", or V4's "Attachment center"), **When** deserialized, **Then** it carries them as
   `AttachmentCenterLatitude`, `AttachmentCenterLongitude` and `AttachmentCenterAltitude`, beside the base machine's;
   a stem without them leaves them at their default, as for the base machine's, and nothing fails (FR-025).

---

### User Story 4 - Downstream keeps its meaning (Priority: P2)

Counting each stem once in ADX gives the same counts after `Id` changes, because the functions no longer depend on
what `Id` is made of.

**Why this priority**: Changing `Id` silently changes `UniqueStems()` otherwise.

**Independent Test**: Forestry.ADX.StanForD's KustoTests and the quickstart counts (contract 03687424: 6,024 unique
stems, 16,659 unique logs) are unchanged.

**Acceptance Scenarios**:

1. **Given** the masked samples, **When** counted with `UniqueStems()` and `UniqueLogs()`, **Then** the counts equal
   those before this change.

### Edge Cases

- **A `MachineKey` or `MachineUserID` holding `_`** (neither forbidden by StanForD's schema): two stems still never
  share an `Id` by accident, since the stem and log keys are digits and a stem's `Id` always ends with one key, a
  log's with two. A stem's `Id` and a log's can read alike (`M_1_2`: machine `M_1`, stem 2; or machine `M`, stem 1,
  log 2), but they are never compared: stems and logs are separate telemetries and tables. The parts are members of
  their own, so nothing needs to split `Id`.
- **A key above `int`'s range** (allowed by StanForD's `KeyType`, `xsd:unsignedLong`, and `LogKey`'s
  `xsd:positiveInteger`): the document fails to deserialize, naming the member, where it is and its class, as for
  any value that cannot be converted. The reason keys are `int` is in the README (FR-024) and the key members'
  documentation, not in the error (limit; a converter per member is #197). A machine passing 2.1 billion stems in its
  lifetime is not expected; the masked samples' keys stay far below it.
- **A machine whose `MachineKey` changes** (a new computer, or memory lost): StanForD's introduction says the
  manufacturer should then change the key, as the computer no longer remembers its earlier keys, so the stems after
  the change get new `Id`s, which is correct. A manufacturer that keeps the key lets old and new stem keys share
  `Id`s (limit; FR-007).
- **A machine reusing stem keys between objects** (against StanForD): two stems share an `Id` (limit; FR-007).
  `ObjectKey` stays a dimension, so another interpretation can include it.
- **No `MachineKey`, or an empty one**: the document fails, naming the machine and the missing key, as a missing
  machine user id does today.
- **A `MachineKey` that is not a GUID**: as the setting says (FR-018): the document fails, naming the machine and
  the key's form; or a diagnostic warning is raised once per machine and document, and deserialization goes on; or
  nothing happens (Forestry.StanForD.Harvesting's default). In every case the key is used as written.
- **A GUID written with braces, in upper case or without dashes**: it parses, so it passes, and stays as written; two
  documents of one machine writing it differently would give different `Id`s (limit; FR-007).
- **No `MachineOwnerID`** (required by StanForD's schema, no `minOccurs`, but not checked): the member is empty;
  nothing fails, since a missing owner id never stops identification.
- **An object without a `ContractNumber`** (optional in StanForD): as the contract number policy's setting says
  (FR-022): a diagnostic warning once per object and document, its stems' and logs' `OperationalContractNumber` empty
  (the default); the document fails, naming the object; or nothing happens. Forestry.ADX.StanForD fails the stem or
  log, naming it and why it needs a contract (FR-022).
- **A contract number holding letters or other characters**: used as written, a string, by Forestry.StanForD.Harvesting
  (FR-021); Forestry.ADX.StanForD fails the stem or log, naming it and the contract's form, so nothing is encoded
  (FR-023).
- **An edited document, rerun with an old `CreationDate`**: deserialized as any other; nothing checks its age.
- **Two machines writing the same non-GUID `MachineKey`**: nothing registers machine keys, so their stems can share an
  `Id` (limit; FR-007).
- **Documents of one machine arriving out of order**: `Id` depends only on the stem's own document, never on earlier
  ones (C5).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `MachineKey` and `MachineOwnerID` MUST be read from `Machine`, as written, onto `Machine`, `Stem` and
  `Log`.
- **FR-002**: Forestry.StanForD.Harvesting MUST construct a stem's `Id` as `{MachineKey}_{StemKey}` and a log's as
  `{MachineKey}_{StemKey}_{LogKey}`, with the abstraction of FR-014.
- **FR-003**: The `Id` property MUST be removed from the common definitions (`ObjectDefinition`,
  `SpeciesGroupDefinition`, `ProductDefinition`, `OperatorDefinition`), and their policy no longer sets it: they are
  dimensions, not metrics.
- **FR-004**: `OperationalContractNumber`, `MachineUserID`, `ObjectKey`, `StemKey` and, on logs, `LogKey` MUST stay as
  members of their own: dimensions, not parts of `Id`.
- **FR-005**: Every value named in the Context table's interpretations MUST be a member of the stem or log it
  identifies (US3).
- **FR-006**: A document without a `MachineKey`, or with an empty one, MUST fail, naming the missing key, whatever
  the setting of FR-018; a `MachineKey` of any form MUST be used as written, never reformatted (S0).
- **FR-007**: Forestry.StanForD's README "Identification" section MUST be rewritten as StanForD's intent: a metric is
  its `MachineKey` plus the keys making it unique within the machine, with Skogforsk's schema text and the
  introduction to StanForD 2010 as the sources; the limits (machine keys hard coded by each manufacturer, not
  registered; keys reused against StanForD); Skogforsk's answer that GUIDs are expected and, as far as it knows,
  implemented; and the samples, where the key's form follows the machine's control system rather than its
  manufacturer, and some control systems write keys that are not GUIDs.
  Forestry.StanForD.Harvesting's README MUST say how it constructs stem and log `Id`s, and name papiNet's and
  Forestry AI's interpretations as configurations elsewhere.
- **FR-008**: The doc comments of the identification abstraction, `Stem`, `Log` and `Machine` MUST say the same as
  their package's README (D0).
- **FR-009**: Forestry.ADX.StanForD's `UniqueStems()` and `UniqueLogs()` MUST group by named columns instead of `Id`,
  keeping their counts (US4).
- **FR-010**: Forestry.StanForD.Harvesting MUST hold the `Stem` and `Log` telemetries, the Harvesting header, their
  deserialization and identification policies, `AddHarvesting` and `HarvestingOptions`, and reference
  Forestry.StanForD; Forestry.StanForD MUST keep the dimensions shared by production messages, their policies and the
  identification abstraction (US1).
- **FR-012**: Every user of the moved types (Forestry.ADX.StanForD, the Harvesting sample, the masking tests) MUST
  reference Forestry.StanForD.Harvesting; the new package MUST build, test and pack in CI like Forestry.StanForD.
- **FR-013**: The constitution's scope and A1 MUST cover Forestry.StanForD.Harvesting (MAJOR amendment, 2.0.0, with
  FR-011's wording and C1's).
- **FR-011**: The constitution's Definitions MUST say the machine key is meant as a GUID, not that it is one.
- **FR-014**: Forestry.StanForD MUST offer one abstraction that constructs an identification from a machine reference
  (the value an interpretation identifies the machine by: `MachineKey` for StanForD's `Id` and papiNet's,
  `MachineUserID` for Forestry AI's) and the keys making a metric unique (`int`, as the key members), appended to it in order, joined by the
  delimiter `_`; it MUST be public, so every message package (Harvesting now, Forwarding later) constructs its `Id`s
  alike, and it MUST hold no message's keys of its own.
- **FR-015**: Constitution C1 MUST cover metrics, not every telemetry: every type extending `Metric` carries an
  identification (machine key plus its keys); context-only telemetries carry none.
- **FR-016**: Forestry.StanForD MUST hold a public abstract base class `Metric`, extending `Telemetry`, with a required
  `Id`; `Stem` and `Log` MUST extend it, and a metric whose `Id` cannot be constructed MUST fail its document, naming
  the metric.
- **FR-017**: The constitution's Definitions, both READMEs and the doc comments of `Machine` and the definitions MUST
  explain that "telemetry" is mechanical: deserialization materialises only telemetries, so context-only entities
  extend `Telemetry` directly because they provide dimensions to the telemetries enumerated, not because they are
  written to big data; what is written out extends `Metric`.
- **FR-018**: Forestry.StanForD MUST hold a machine key policy checking, by parsing, that `MachineKey` is a GUID,
  with a setting for a key that is not: fail, warn or ignore. The policy's default MUST be fail (StanForD's rule);
  Forestry.StanForD.Harvesting MUST use the policy with ignore as its default, configurable through
  `HarvestingOptions`, and its README MUST say why: manufacturers hard code the key, and machines of some control
  systems write keys that are not GUIDs, although Skogforsk expects GUIDs.
  `MachineKey` MUST stay a string.
- **FR-019**: A warning MUST be a diagnostic event through .NET's built-in diagnostics (the mechanism is the plan's),
  never a dependency on a logging framework, so a client's logging can listen and react; it MUST name the machine
  and the problem, and carry no more of the document than that.
- **FR-020**: The machine user id MUST NOT be checked for form; `MachineUserID` and the other user ids MUST stay
  strings on the metrics. The Harvesting README's validation goal ("the machine user ID, when present, is a number")
  MUST be removed, and its machine key goal replaced by FR-018's setting.
- **FR-021**: The Harvesting README's validation goals MUST keep "the creation date is present" (StanForD's schema
  requires it) and drop "neither too old nor in the future" and "made of digits"; the contract number MUST stay a
  string, used as written.
- **FR-022**: Forestry.StanForD MUST hold a contract number policy for an object without a contract number, with a
  setting: fail, warn or ignore; warn by default, as a diagnostic (FR-019), once per object and document.
  Forestry.StanForD.Harvesting MUST use it with the same default, configurable through `HarvestingOptions`, and its
  README MUST say why (StanForD global and the contract optional; required in the Swedish market). Unless the setting
  fails, the stems' and logs' `OperationalContractNumber` is empty. Forestry.ADX.StanForD MUST fail such a stem or log,
  naming it and saying its blob partitions and the Forestry AI interpretation need a contract.
- **FR-023**: Forestry.ADX.StanForD MUST accept only a contract number made of digits (0-9) and fail any other
  stem or log, naming it and saying the contract must be digits; no value in a partition, blob path or file name is
  encoded, so the `Contract` partition column always equals `OperationalContractNumber`. The partition layout (day,
  contract) stays fixed. The machine part of a file name stays as today (marks removed, other characters `-`; the
  telemetries keep the real name).
- **FR-024**: Both READMEs MUST highlight where StanForD's documentation falls short, each point with what the package
  does about it: the contract number's form is not defined; the machine key is required to be a GUID, while machines
  of some control systems write other forms; whether an element is required is stated only by the schema's
  structure (`minOccurs`), not in its text; the introduction to StanForD 2010 explaining keys is a draft; the
  uniqueness of keys (stems, logs, loads) is spread over each key's description; keys are typed `unsignedLong`
  (`LogKey` `positiveInteger`, unbounded) without grounds, while the package holds them as `int`, since 2.1 billion
  stems is beyond a machine's lifetime.
  Forestry.ADX.StanForD's README MUST say why it holds the contract to digits.
- **FR-025**: `Stem` MUST carry the position of the tree where the crane tip held it when felling, as
  `AttachmentCenterLatitude`, `AttachmentCenterLongitude` and `AttachmentCenterAltitude`, from `StemCoordinates` with
  `receiverPosition` "Attachment center" (V4) or "Crane tip position when felling the tree" (StanForD 2010 version 3),
  signed by their category as the base machine's are; they are dimensions, written out with the stem
  (Forestry.ADX.StanForD's `Stems` gains the three columns), never part of `Id`. A stem without them leaves them at
  their default, as the base machine's are left. Other receiver positions ("Product position", "Other") stay ignored.

### Key Entities

- **`MachineKey`**: the machine's own key from StanForD `Machine/MachineKey`; meant as a globally unique GUID, hard
  coded by the manufacturer (perhaps from chassis number and manufacturer), that the manufacturer should change when
  the machine loses its memory of used keys; not registered anywhere. Skogforsk expects a GUID; in practice its form
  follows the machine's control system, not its manufacturer, as StanForD's "hard coded by the manufacturer" would
  suggest.
- **`MachineOwnerID`**: the machine's owner's id for it, from StanForD `Machine/MachineOwnerID`; a dimension, for
  papiNet's `AssignedByMachineOwnerID`.
- **Identification (intent)**: StanForD's rule, expressed by Forestry.StanForD: a metric is identified by its
  machine's `MachineKey` plus the keys making it unique within that machine; a sub-key within its parent.
- **Identification abstraction**: Forestry.StanForD's construction of that rule, used by every message package
  (FR-014): a machine reference and its keys (`int`), joined by the delimiter `_`.
- **Machine reference**: the value an interpretation identifies a machine by: `MachineKey` (StanForD, papiNet),
  `MachineUserID` (Forestry AI), or another of the machine's ids.
- **`Id`**: a metric's identification as constructed by its message package (a stem, a log): its keys joined by `_`;
  never a global identifier on its own. Dimensions have none.
- **`Metric`**: Forestry.StanForD's abstract base class for the telemetries enumerated and written to big data (stem,
  log; later load), extending `Telemetry` with a required `Id` (FR-016).
- **Context-only telemetry**: a class extending `Telemetry` directly (`Machine`, `ObjectDefinition`,
  `SpeciesGroupDefinition`, `ProductDefinition`, `OperatorDefinition` and their parts). "Telemetry" is the mechanical
  term of Forestry.Serialization for what deserialization materialises; these are materialised only so policies can
  find them in the context and copy their values onto metrics as dimensions (FR-017).
- **Dimension**: a value describing a metric, copied onto it from the context (machine, object, species group,
  product, operator).
- **Interpretation**: a rule for which values identify a stem; StanForD's is `Id`, the others are configurations in
  Forestry.ADX.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In the masked samples, the number of distinct stem `Id`s equals the number of distinct
  `MachineKey` + `StemKey` pairs (35,605 locally).
- **SC-002**: Every copy of a stem in the samples has the same `Id` as its other copies.
- **SC-003**: For each of the three interpretations, a stem's and a log's identity can be built from its members alone
  (a test per interpretation).
- **SC-004**: The ADX counts of the quickstart (6,024 stems, 16,659 logs for contract 03687424) are unchanged.
- **SC-005**: Deserialization time per stem is unchanged within the performance test's margin (C5).
- **SC-006**: Every masked sample gives the same number of stems and logs after the move as before.

## Assumptions

- Skogforsk's public V4p1 schema and *Introduction to StanForD 2010: structural descriptions and implementation
  recommendations* (Skogforsk and Metsäteho, draft of 2020-08-20, page 7, "Key") are the sources: keys are set
  automatically by the machine, never by a user of the data; `MachineKey` must be a GUID, is hard coded by the
  manufacturer and should normally be changed when the computer's memory units are replaced; `StemKey` is unique for
  a `MachineKey` and never reset; a log's key is reset for each stem; machine × stem × log is always unique.
- Skogforsk's answer by e-mail (2026-12-08) is summarised, not quoted, and names no person, since the repository is
  public. Its public reference for manufacturers following the GUID is *Virkesvärdestest 2025: Ännu bättre precision,
  men tecken på avmattning* (Skogforsk, kunskapsbanken, 2026),
  https://www.skogforsk.se/kunskapsbanken/kunskapsartiklar/2026/virkesvardestest-2025-annu-hogre-precision-men-tecken-pa-avmattning/.
- `_` is chosen as the delimiter (2026-12-08, replacing `#`): it needs no encoding in URLs, blob paths, KQL, JSON, CSV
  or file names (`#` starts a URL fragment), and papiNet's use case 05 already writes a log id as `StemKey_LogKey`,
  which a log's `Id` ends with. `-` is avoided because a GUID holds dashes. The parts are members of their own
  (FR-004), so `Id` is for reading and grouping, not for splitting.
- papiNet's interpretation is taken from its public use case 05 and V2R31 data dictionary; Forestry AI's from
  Forestry.ADX spec 002.
- One silo, one constitution: Forestry.StanForD.Harvesting joins the StanForD silo rather than getting a spec-kit
  setup of its own.
- Warnings follow the Azure SDK for .NET: its libraries write events to an `EventSource` and leave logging to the
  client, which can forward them (e.g. to `ILogger`); Forestry.Core builds on System.ClientModel, which does the same.
  The plan's research confirms the mechanism and its names; these are the first diagnostics of the StanForD
  packages, so they set the pattern for later checks.
- Breaking `Id` and moving types to another package is acceptable: nothing is released (1.0.0-beta), and the uploaded test blobs are deleted.
- The Identity Observer, the manifest and the papiNet and Forestry AI implementations are out of scope (Forestry.ADX).
