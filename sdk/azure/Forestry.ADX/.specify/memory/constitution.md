# Forestry ADX Constitution

Rules no design decision may override, for the ADX silo (Forestry.ADX) only. Each rule names the
spec-kit area it covers (Architecture, Code quality, Security, Documentation, Workflow). Terms are
defined under Definitions. 1.0.0 agreed by the developer (2026-12-02), drafted by Claude.

**Scope**: the package `Forestry.ADX` in `sdk/azure/Forestry.ADX/` and its tests: the Azure Data
Explorer client, which observes deserializations into partitioned collections of telemetries and
sends the sealed collections to Azure Blob Storage, where ADX reads them as external tables. And the
bridge package `Forestry.ADX.StanForD` in `sdk/azure/Forestry.ADX.StanForD/` and its tests: presets and
upload methods for StanForD documents (e.g. `AddHarvesting`, `UploadHarvestingAsync`, `AddForwarding`,
`UploadForwardingAsync`), and scripts
defining ADX's external tables and functions over the uploaded blobs, which the user runs. Out of
scope: querying (NL→KQL lives in Chat); calling ADX itself; reading documents into telemetries (Forestry.Serialization and the format and
standard packages); replaying documents already sent; SDK engineering (governed by `eng/`).

## Core Principles

### C0. Built on the SDK's own pieces

- **Covers**: Architecture
- **Rule**: Forestry.ADX MUST observe deserializations through Forestry.Serialization's observer
  factories, write collections through the SDK's writers (JSON Lines during the POC), and send
  through System.ClientModel's pipeline created with Forestry.Core's defaults. It MUST NOT
  re-implement any of them.
- **Rationale**: The client is where the SDK's libraries come together (root README, Big data
  clients); a second reader, writer or pipeline would drift from the first.
- **Checked by**: Each public type's reason to exist, stated in the spec's data model, naming which
  SDK piece it builds on.

### C1. Blob Storage only

- **Covers**: Architecture
- **Rule**: Forestry.ADX MUST talk to Azure Blob Storage only. It MUST NOT call ADX, and MUST NOT
  reference the Kusto libraries (`Microsoft.Azure.Kusto.Data`, `Microsoft.Azure.Kusto.Ingest`).
  Calling ADX, e.g. queued ingestion, is a new package or an amendment.
- **Rationale**: ADX reads the blobs in place as external tables (developer, 2026-12-02); the Kusto
  libraries are heavy and bring their own authentication, storage clients and Azure.Core.
- **Checked by**: The package references (A1); no ADX endpoint in the client's options.

### C2. The layout is ADX's analysis design

- **Covers**: Architecture
- **Rule**: Each collection MUST hold one telemetry type and one partition. Partition folders and
  file names MUST be derived only from the telemetries and the client's options, and MUST be written
  down in the README in the form ADX's external tables declare them.
- **Rationale**: The external tables in ADX are defined over this layout; a layout that cannot be
  told from the README cannot be declared or pruned by ADX.
- **Checked by**: Tests for each partition and file name; the README's layout section.

### C3. Bounded memory

- **Covers**: Architecture
- **Rule**: The client MUST NOT hold a whole document, or an unbounded collection, in memory.
  Collections are sealed on a size the options bound, or at the end of their document, and the
  client's memory MUST stay bounded however large the input.
- **Rationale**: Production documents and batches are large; deserialization is forward-only for
  the same reason.
- **Checked by**: Performance tests (trait `Category=Performance`) measuring allocations against
  growing inputs.

### C4. Portable concepts

- **Covers**: Architecture
- **Rule**: Every public piece MUST be expressible on Microsoft's vendor-neutral client cores for
  Java (`io.clientcore:core`) and Python (`corehttp`), or be listed in the README as .NET only.
- **Rationale**: Forestry's code is to be ported to Java, Python and other languages (Core C1).
- **Checked by**: The counterpart named for each public type in the spec's data model.

### C5. Test-first

- **Covers**: Code quality
- **Rule**: Each assertion row MUST get a test shell before code is written. The developer reviews
  the shells in a test review task before any code.
- **Rationale**: Same as the other silos.
- **Checked by**: Every assertion row maps to a test; the review task is closed before coding.

### C6. Design ownership

- **Covers**: Workflow
- **Rule**: The developer owns the constitution and every spec-kit input. AI decisions are proposals
  until the developer confirms them.
- **Rationale**: Same as the other silos.
- **Checked by**: Confirmed decisions; review tasks closed by the developer.

### D0. Public documentation

- **Covers**: Documentation
- **Rule**: XML doc comments on every public member. The README shows how to create the client,
  the blob layout (C2), how collections are sealed and sent, and the options; every example in it is
  a test.
- **Rationale**: The README is how a developer, and whoever declares the external tables, understands
  the client at once; examples that are tests cannot drift from the code.
- **Checked by**: The build warns on missing XML docs; a test per README example.

### S0. Credentials stay out of sight

- **Covers**: Security
- **Rule**: The client MUST take its credential as System.ClientModel's `AuthenticationTokenProvider`
  (which Azure.Identity's credentials satisfy, e.g. `DefaultAzureCredential`), and MUST NOT write the
  values of tokens, credential headers (e.g. `Authorization`) or credential query parameters (e.g. a
  SAS `sig`) into exceptions, diagnostics or anything else it writes.
- **Rationale**: A leaked token or SAS grants access to the storage account.
- **Checked by**: Tests sending with credentials and searching what is written for them.

## Additional Constraints

- **A0** (Code quality): Targets the SDK's supported target frameworks, as defined in the
  engineering constitution (`eng/.specify/memory/constitution.md`, Definitions).
- **A1** (Architecture): References the SDK's own packages (Forestry.Serialization and its JSON
  Lines writer, Forestry.Core) and System.ClientModel, nothing else: no Azure.Core, no Azure.Identity,
  no Azure.Storage.Blobs, no Kusto library, no third-party NuGet package. Forestry.ADX knows no
  standard (e.g. StanForD); the bridge Forestry.ADX.StanForD references Forestry.ADX and the StanForD
  packages that read a message, Forestry.StanForD.Harvesting and Forestry.StanForD.Forwarding (and what
  they bring, Forestry.StanForD included) and nothing else.
- **A2** (Workflow): Builds follow the SDK's shared engineering (`Directory.Build.props`, `eng/`,
  `doc/dev/`), referenced, not copied.
- **A3** (Code quality): Every test labels its steps `// Arrange`, `// Act`, `// Assert`, and no test
  uses the network: a mock transport, or a local listener. Slow tests carry the trait
  `Category=Performance`, are left out of the default run by the test project's `.runsettings`, and
  gate the end of every user story.
- **A4** (Security): No real StanForD document, contract or actor appears in tests, examples or
  history; masked samples only.

## Definitions

- **ADX**: Azure Data Explorer, the platform that analyses the telemetries; Kusto is its engine.
- **External table**: An ADX table defined over files in Blob Storage, read in place, not ingested.
- **Collection**: Telemetries of one type and one partition, gathered by the client's observer and
  written in the client's format.
- **Partition**: The values (e.g. contract, date) that place a collection in a folder of the layout.
- **Sealed collection**: A collection that takes no more telemetries and is ready to send.
- **Layout**: The container, partition folders and file names the client writes, as external tables
  declare them.

## Governance

- **G0** (Workflow): The spec-kit markdown is the source of truth and MUST NOT diverge from the code.
  Board features, tasks and bugs are motivators for moving forward: they may diverge from the truth,
  the spec-kit markdown may not.
- **G1** (Workflow): Changing a principle is a deliberate amendment (versioned, dated, with a reason).
  Versions follow MAJOR (principle removed or redefined), MINOR (principle or section added), PATCH
  (wording only). A version takes effect when merged to `main`.
- **G2** (Workflow): Until a working `1.0.0-beta` exists, the developer is the only contributor.

## Amendments

- **1.3.0** (2026-12-21, agreed by the developer, takes effect on merge to `main`). Reason: Forwarding
  documents are now read by a package of their own, Forestry.StanForD.Forwarding, and the bridge uploads
  them too (spec 005). MINOR: Scope adds Forwarding's upload methods; A1 adds the package to what the
  bridge references.

- **1.2.2** (2026-12-10, agreed by the developer, takes effect on merge to `main`). Reason: other Azure
  products may ingest metrics too, so the folder is named for Azure rather than for ADX (developer,
  2026-12-10). PATCH: Scope's folders move from `sdk/adx/` to `sdk/azure/`; the packages and their names
  are unchanged.

- **1.2.1** (2026-12-09, agreed by the developer, takes effect on merge to `main`). Reason: StanForD's
  Harvesting moved into a package of its own, Forestry.StanForD.Harvesting, built on Forestry.StanForD
  (StanForD spec 003, #188). PATCH: A1 names the package the bridge references; what it bridges is
  unchanged.

- **1.2.0** (2026-12-04, agreed by the developer, takes effect on merge to `main`). Reason: the README
  can tell a user to count each stem once only if there is a function to do it with, and that needs the
  external tables (#189, `Harvesting.kql`). MINOR: Scope adds the scripts the user runs; the packages
  still never call ADX (C1).

- **1.1.0** (2026-12-02, agreed by the developer, takes effect on merge to `main`). Reason: a user should
  only create the client and upload, with StanForD presets (partitions, block sizes, telemetries) set up
  by a bridge package rather than by hand (developer, 2026-12-02). MINOR: Scope adds the bridge
  `Forestry.ADX.StanForD`; A1 says what it references, and that Forestry.ADX knows no standard.

- **1.0.0** (2026-12-02, agreed by the developer as drafted, takes effect on merge to `main`). First
  version, drafted by Claude.

**Version**: 1.3.0 | **Ratified**: 2026-12-02 | **Last Amended**: 2026-12-21
