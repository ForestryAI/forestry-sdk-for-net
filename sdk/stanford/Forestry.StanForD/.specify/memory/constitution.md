# Forestry StanForD Constitution

Rules no design decision may override, for the StanForD silo (Forestry.StanForD, Forestry.StanForD.Harvesting and
Forestry.StanForD.Forwarding) only. Each rule names the spec-kit area it covers (Architecture, Code quality,
Security, Documentation, Workflow). Terms are defined under Definitions. Agreed by the developer in #90
(2026-11-11).

**Scope**: the packages `Forestry.StanForD`, `Forestry.StanForD.Harvesting` and `Forestry.StanForD.Forwarding` in
`sdk/stanford/` and their tests: Forestry.StanForD holds what StanForD's production messages share (the machine, the
common definitions, their policies) and the tools message packages build on (`Metric`, the shared checks);
Forestry.StanForD.Harvesting holds the Harvesting telemetry types and the policies interpreting StanForD Harvesting
(`hpr`) XML; Forestry.StanForD.Forwarding holds the same for StanForD Forwarding (`fpr`) XML; and the StanForD
samples in `samples/stanford/`: masked documents, the masking tool, and the Harvesting and Forwarding samples.
Masked documents of Harvesting quality control are committed as samples; reading them is out of scope. Also out of
scope: reading XML and building telemetries (governed by the reader and deserialization constitutions); StanForD's
non-XML format; writing telemetries to storage; SDK engineering (governed by `eng/`).

## Core Principles

### C0. XML to a big data format

- **Covers**: Architecture
- **Rule**: Telemetry types MUST be flat: every member is a single value, a primitive C# type or a
  single-value struct that parses from and formats to a byte span or string (e.g. `Guid`,
  `DateTimeOffset`). Never composite structs, nested objects or collections. No type mirrors
  StanForD's hierarchy.
- **Rationale**: Production StanForD is big data; a single value per member could become one column
  in a column-based format (Parquet read by ADX in this POC). The final format (Parquet, JSON, CSV,
  an application) is the user's.
- **Checked by**: A test over every telemetry type's members.

### C1. Every metric can be identified

- **Covers**: Architecture
- **Rule**: Every metric MUST have the members that identify it, each as a member of its own and never combined into
  one. Which members those are varies by interpretation: StanForD's are the machine key and the keys that make the
  metric unique within the machine, while papiNet's add the object key. A metric MUST have at least the members of
  StanForD's interpretation, and those of every other interpretation its spec names. Where keys can start again (a
  wiped machine), the members that reveal it are included. The StanForD packages do not choose an interpretation;
  whoever writes the metrics to storage does. Context-only telemetries need no such members.
- **Rationale**: Metrics from many machines are joined, deduplicated and counted, and keys are only unique per machine.
  No single interpretation suits everyone: machine keys are not registered and not always GUIDs, and a wiped machine
  starts its keys again. A combined `Id` fixes one interpretation in the data and only repeats other members.
- **Checked by**: Tests per metric that each interpretation's members are set, and that metrics from two machines with
  equal keys can be told apart by them.

### C2. Every telemetry timestamped

- **Covers**: Architecture
- **Rule**: Every telemetry type MUST carry at least one timestamp, traced to its source in the StanForD
  document.
- **Rationale**: Big data stays historical; a subset of timestamps partitions the data.
- **Checked by**: Tests per telemetry type; the spec names each timestamp's source.

### C3. Members serve query groups

- **Covers**: Architecture
- **Rule**: Every telemetry member MUST trace to a use in at least one query group, usually by actor: a
  filter, a grouping, a summary or similar.
- **Rationale**: Analytics is by group; members chosen from the schema alone grow columns nobody
  queries.
- **Checked by**: The spec traces each member to its use(s) in its group(s).

### C4. StanForD's rules as policies

- **Covers**: Architecture
- **Rule**: What StanForD's rules ask for while reading (timestamps, conditional mapping) MUST be
  policies on `Forestry.Serialization`. The package never reads XML itself. Generic XML attributes
  creating such policies may replace them later.
- **Rationale**: One reader and one deserializer for every media; StanForD knowledge stays in its
  package.
- **Checked by**: Project references; no reader use in `src/`.

### C5. Size affects only time

- **Covers**: Architecture
- **Rule**: A policy's state MUST NOT grow with the number of metrics in a document (stems, logs, partial
  loads). It may hold the machine key, the current stem or load and the loaded common definitions.
- **Rationale**: Documents from live machines can be very large (bad settings, poor mobile
  coverage); CPU and memory per telemetry must stay flat.
- **Checked by**: A performance test comparing a small and a large document.

### C6. Test-first

- **Covers**: Code quality
- **Rule**: Each assertion row MUST get a test shell before code is written. The developer reviews
  the shells in a test review task before any code.
- **Rationale**: Same as the other silos.
- **Checked by**: Every assertion row maps to a test; the review task is closed before coding.

### C7. Design ownership

- **Covers**: Workflow
- **Rule**: The developer owns the constitution and every spec-kit input. AI decisions are proposals
  until the developer confirms them.
- **Rationale**: Same as the other silos.
- **Checked by**: Confirmed decisions; review tasks closed by the developer.

### D0. Public documentation

- **Covers**: Documentation
- **Rule**: XML doc comments on every public member; README and ARCHITECTURE describe the telemetries,
  the members that identify them, their timestamps and policies.
- **Rationale**: The package is public on GitHub.
- **Checked by**: The build warns on missing XML docs; the pages match the code.

### S0. No silently wrong values

- **Covers**: Security
- **Rule**: A value MUST NOT be set on a member it does not belong to. Content that matches no
  condition is ignored or fails, as the policy's option says, never guessed.
- **Rationale**: A wrong volume or diameter in big data is worse than a missing one: it is invisible
  in aggregates.
- **Checked by**: Tests for unmatched and ambiguous occurrences, both options.

### S1. No identifying data committed

- **Covers**: Security
- **Rule**: Real StanForD documents of any message MUST NOT be committed. Only masked samples are, from
  which no device, actor, contract or geography can be identified. Documents are masked outside the
  repository, so a real one never enters the working tree; a deny-list test refuses a sample holding a
  real value; the developer reviews every sample before it is committed.
- **Rationale**: The repository is public, and git keeps every commit: a real name, contract or
  coordinate committed once stays in the history. A forest owner could recognise a harvest from its
  geography alone.
- **Checked by**: The deny-list test (the real values kept outside the repository); the developer's
  review of each sample.

## Additional Constraints

- **A0** (Code quality): Targets the SDK's supported target frameworks, as defined in the engineering
  constitution (`eng/.specify/memory/constitution.md`, Definitions).
- **A1** (Architecture): Forestry.StanForD references only `Forestry.Serialization` and `Forestry.Serialization.Xml`
  among SDK packages; Forestry.StanForD.Harvesting and Forestry.StanForD.Forwarding each reference Forestry.StanForD
  (and through it the same), never each other; no third-party NuGet dependencies. Samples may reference any SDK
  package (e.g. Forestry.Raindrop for masking, Forestry.Serialization.JsonLines for the Harvesting and Forwarding
  samples).
- **A2** (Architecture): Telemetries and policies follow Skogforsk's published schemas in `schemas/`; a type
  built against an older schema version is checked, not assumed valid.
- **A3** (Workflow): Builds follow the SDK's shared engineering (`Directory.Build.props`, `eng/`,
  `doc/dev/`), referenced, not copied.
- **A4** (Code quality): Every test labels its steps `// Arrange`, `// Act`, `// Assert`. A test reads its own short
  fragment of its message; real-shaped documents back the end-to-end and performance tests: the committed masked
  samples in `samples/stanford/documents/`, or the folder `STANFORD_HPR_FOLDER` (Harvesting) or
  `STANFORD_FPR_FOLDER` (Forwarding) names when it is set. Slow tests carry the trait `Category=Performance`, are
  left out of the default run by the test project's `.runsettings`, and gate the end of every user story.

## Definitions

- **StanForD document**: A StanForD 2010 XML document of one message.
- **Harvesting document**: A StanForD document of the Harvesting message (`hpr`).
- **Forwarding document**: A StanForD document of the Forwarding message (`fpr`).
- **Telemetry type**: A class extending `Forestry.Serialization.Telemetry`, flat like a record. The term is
  mechanical: deserialization materialises only telemetries, so an entity read only to give dimensions to others
  extends `Telemetry` too.
- **Metric**: A written record (stem, log, partial load, object end). Its information comes primarily from one
  telemetry, but also from related ones, flattened into the same record. Its type is enumerated by deserialization
  and extends Forestry.StanForD's `Metric`.
- **Context-only telemetry**: A telemetry type extending `Telemetry` directly (the machine, the common definitions
  and their parts), materialised only so policies can copy its values onto metrics as dimensions; never enumerated.
- **Common definition**: An external entity loaded into the machine (contract/object, species group,
  product, operator, location, delivery, ...).
- **User Id**: A common definition's external reference.
- **Key**: A running number created by the machine for a stem, log, load or common definition; the machine
  key is meant as a GUID, but machines of some control systems write other forms.
- **Interpretation**: Somebody's view of which members identify a metric, e.g. StanForD's, papiNet's or Forestry
  AI's. It is used only when writing to storage, and chosen there, outside the StanForD packages.
- **Identification**: What identifies one metric: the values of the members the interpretation chose.
- **Duplicate**: A metric whose identification has been written already.
- **Fingerprint**: Values of a metric that its duplicates always repeat (e.g. a stem's number, DBH and butt log
  length), telling a duplicate from a different metric under a reused key.
- **Timestamp**: A creation or modification time carried to a telemetry from what it references.
- **Conditional mapping**: Setting a member from an element's content when the element's own
  attribute values meet a condition.
- **Single value**: A member value that is one value, not composed of others: a primitive C# type or
  a struct like `Guid` or `DateTimeOffset` that parses from and formats to a byte span or string. It may be nullable
  (`decimal?`), where a missing value must be told from 0.
- **Query group**: Likely queries grouped by kind, usually by actor; telemetry members are chosen from
  their filters, groupings, summaries and similar uses.
- **Actor**: Who or what analysis is grouped by: an operator, a machine, a contract and the parties
  behind it.

## Governance

- **G0** (Workflow): The spec-kit markdown is the source of truth and MUST NOT diverge from the code.
  Board features, tasks and bugs are motivators for moving forward: they may diverge from the truth,
  the spec-kit markdown may not.
- **G1** (Workflow): Changing a principle is a deliberate amendment (versioned, dated, with a reason).
  Versions follow MAJOR (principle removed or redefined), MINOR (principle or section added), PATCH
  (wording only). A version takes effect when merged to `main`.
- **G2** (Workflow): Until a working `1.0.0-beta` exists, the developer is the only contributor.

## Amendments

- **4.0.0** (2026-12-29, C1 agreed by the developer; takes effect on merge to `main`). Reason: nobody uses a metric's
  `Id`, which only repeats other members; identifying a metric matters when it is written to storage (StanForD spec
  005). MAJOR, since C1 is redefined (G1); the packages are only released as release candidates: C1 asks for the members
  that identify a metric instead of an `Id`, and the StanForD packages choose no interpretation; C4 no longer covers
  identification, and is renamed so *interpretation* has one meaning; the Scope drops the identification abstraction;
  D0 wording; Definitions: *Metric*, *Identification* and *Fingerprint* redefined, *Interpretation* and *Duplicate*
  added, as in `doc/Terms.md`.

- **3.1.0** (2026-12-17, agreed by the developer; takes effect on merge to `main`). Reason: reading
  Forwarding documents (StanForD spec 004). MINOR, since no principle is removed or redefined: the Scope covers
  Forestry.StanForD.Forwarding and its sample; C2, C5 and A4 say StanForD document, metrics and fragment where they
  named Harvesting only; A1 lets Forwarding reference Forestry.StanForD, and keeps the message packages apart;
  Definitions: *StanForD document* and *Forwarding document* added, *Metric*, *Common definition* and *Key* name
  Forwarding's, *Single value* may be nullable.

- **3.0.0** (2026-12-13, agreed by the developer in #191, takes effect on merge to `main`). Reason: StanForD's
  identification hit practical limits (papiNet's practice, a wiped machine), so an `Id` combines user ids and keys as
  an interpretation chooses, with a fingerprint where keys can start again (Forestry.ADX spec 003, R12 and R15).
  MAJOR, since C1 is redefined (G1); acceptable before the first publish to NuGet: C1 allows a configured
  identification with StanForD's as the default; Definitions: *Identification* redefined, *Fingerprint* added.

- **2.0.0** (2026-12-09, agreed by the developer in #188, takes effect on merge to `main`). Reason:
  Forestry.StanForD.Harvesting split out, and identification made StanForD's (StanForD spec 003). MAJOR, since C1 is
  redefined (G1); a major change is acceptable for every package until its first publish to NuGet (developer,
  2026-12-09): the Scope and A1 cover Forestry.StanForD.Harvesting; C1 covers metrics, not every telemetry;
  Definitions: *Telemetry type* is mechanical, *Metric* and *Context-only telemetry* added, the machine key meant as a
  GUID, *Identification* StanForD's intent.

- **1.1.0** (2026-11-29, agreed by the developer in #155, takes effect on merge to `main`). Reason:
  masked StanForD samples (#155). MINOR: S1 added (no identifying data committed); the Scope extended
  to `samples/stanford/`; A1 lets samples reference any SDK package; A4's real-document tests read the
  committed masked samples.

- **1.0.2** (2026-11-26, found in #137, takes effect on merge to `main`). Reason: C6 wording fix
  (PATCH): "assertion telemetry" back to "assertion row", renamed by mistake in 1.0.1. An assertion
  row is a row of an assertion table, not a telemetry.

- **1.0.1** (2026-11-25, agreed by the developer in #142, takes effect on merge to `main`). Reason:
  *Row* is renamed *Telemetry* (what forestry devices emit, measured at a distance) and
  Forestry.Deserialize is renamed Forestry.Serialization. Wording only (PATCH): "row" -> "telemetry"
  throughout, including the titles of C1 and C2; Definitions: Row type renamed Telemetry type.

- **1.0.0** (2026-11-11, agreed by the developer in #90, takes effect on merge to `main`). First
  version, from the assertion table in #90.

**Version**: 4.0.0 | **Ratified**: 2026-11-11 | **Last Amended**: 2026-12-29
