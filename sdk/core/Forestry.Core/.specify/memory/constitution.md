# Forestry Core Constitution

Rules no design decision may override, for the Core silo (Forestry.Core) only. Each rule names the
spec-kit area it covers (Architecture, Code quality, Security, Documentation, Workflow). Terms are
defined under Definitions. 1.0.0 and 2.0.0 agreed by the developer in #171 (2026-11-30), drafted by
Claude.

**Scope**: the package `Forestry.Core` in `sdk/core/Forestry.Core/` and its tests: the
Forestry-specific pieces on top of System.ClientModel's pipeline (defaults, policies and helpers that
Forestry's clients share). Out of scope: the pipeline itself (System.ClientModel's); collecting
telemetries into collections (#141) and partitions (#147); clients and their resources (e.g. ADX);
authentication; SDK engineering (governed by `eng/`).

## Core Principles

### C0. Built on System.ClientModel

- **Covers**: Architecture
- **Rule**: Forestry's clients MUST use System.ClientModel's pipeline (`ClientPipeline`,
  `PipelinePolicy`, `PipelineTransport` and the rest) as it is. Forestry.Core MUST NOT re-implement a
  type System.ClientModel has; it adds only what Forestry's clients share and System.ClientModel
  lacks.
- **Rationale**: System.ClientModel is vendor-neutral, MIT-licensed and maintained by Microsoft
  (the OpenAI .NET SDK and Azure.Core build on it); a pipeline of Forestry's own is code to write,
  test and port without a reason.
- **Checked by**: Each public type's reason to exist, stated in the spec's data model, naming what
  System.ClientModel lacks.

### C1. Portable concepts

- **Covers**: Architecture
- **Rule**: Every public piece MUST be expressible on Microsoft's vendor-neutral client cores for
  Java (`io.clientcore:core`) and Python (`corehttp`), or be listed in the README as .NET only.
- **Rationale**: Forestry's code is to be ported to Java, Python and other languages; there, the same
  pieces sit on those cores.
- **Checked by**: The counterpart named for each public type in the spec's data model.

### C2. Upstream gaps worked around in the open

- **Covers**: Architecture
- **Rule**: A known defect or gap in System.ClientModel that affects Forestry's clients MUST be
  worked around in Forestry.Core only with a link to the upstream issue, listed in the README, and
  covered by a test that shows the gap; the workaround MUST be removed once a fixed version is
  referenced.
- **Rationale**: Workarounds without a trail outlive their reason and hide upstream behaviour from
  readers.
- **Checked by**: The README's list of gaps; a test per gap.

### C3. Safe retries by default

- **Covers**: Architecture
- **Rule**: Pipelines built with Forestry.Core's defaults MUST retry with a growing delay, capped,
  honouring `Retry-After`, stopping on cancellation, and never retrying content that cannot be sent
  again.
- **Rationale**: Uploads to storage fail transiently; a retry without delay hammers the resource,
  one without bound never ends.
- **Checked by**: Tests with a mock transport and a replaced `TimeProvider` or measured delays,
  never against the network.

### C4. Test-first

- **Covers**: Code quality
- **Rule**: Each assertion row MUST get a test shell before code is written. The developer reviews
  the shells in a test review task before any code.
- **Rationale**: Same as the other silos.
- **Checked by**: Every assertion row maps to a test; the review task is closed before coding.

### C5. Design ownership

- **Covers**: Workflow
- **Rule**: The developer owns the constitution and every spec-kit input. AI decisions are proposals
  until the developer confirms them.
- **Rationale**: Same as the other silos.
- **Checked by**: Confirmed decisions; review tasks closed by the developer.

### D0. Public documentation

- **Covers**: Documentation
- **Rule**: XML doc comments on every public member. The README explains why Forestry builds on
  System.ClientModel, links it, shows how a client builds a pipeline and uses policies at each
  position, and lists the gaps worked around (C2); every example in it is a test.
- **Rationale**: The README is how a developer understands the pipeline at once; examples that are
  tests cannot drift from the code.
- **Checked by**: The build warns on missing XML docs; a test per README example.

### S0. Credentials stay out of sight

- **Covers**: Security
- **Rule**: Forestry.Core's policies, exceptions and anything else it writes MUST NOT contain the
  values of credential headers (e.g. `Authorization`) or credential query parameters (e.g. a SAS
  `sig`).
- **Rationale**: Clients will send to storage with tokens and SAS; a leaked one grants access.
- **Checked by**: Tests running Forestry.Core's policies on requests with credentials and searching
  what is written for them.

## Additional Constraints

- **A0** (Code quality): Targets the SDK's supported target frameworks, as defined in the
  engineering constitution (`eng/.specify/memory/constitution.md`, Definitions).
- **A1** (Architecture): References System.ClientModel and nothing else: no other SDK package, no
  Azure.Core, no third-party NuGet package.
- **A2** (Workflow): Builds follow the SDK's shared engineering (`Directory.Build.props`, `eng/`,
  `doc/dev/`), referenced, not copied.
- **A3** (Code quality): Every test labels its steps `// Arrange`, `// Act`, `// Assert`, and no test
  uses the network: a mock transport, or a local listener. Slow tests carry the trait
  `Category=Performance`, are left out of the default run by the test project's `.runsettings`, and
  gate the end of every user story.

## Definitions

- **System.ClientModel**: Microsoft's vendor-neutral .NET client infrastructure: the client
  pipeline, its policies and transports, client results and errors.
- **Pipeline**: System.ClientModel's `ClientPipeline`: the ordered policies a client sends every
  message through, ending in the transport.
- **Policy**: One step of the pipeline; it acts on the message and passes it to the next policy.
- **Position**: Where a policy runs: per call, per try, or before the transport.
- **Gap**: A defect or missing piece in System.ClientModel that affects Forestry's clients.
- **Forestry piece**: A public type in Forestry.Core: a default, policy or helper Forestry's clients
  share on top of System.ClientModel.

## Governance

- **G0** (Workflow): The spec-kit markdown is the source of truth and MUST NOT diverge from the code.
  Board features, tasks and bugs are motivators for moving forward: they may diverge from the truth,
  the spec-kit markdown may not.
- **G1** (Workflow): Changing a principle is a deliberate amendment (versioned, dated, with a reason).
  Versions follow MAJOR (principle removed or redefined), MINOR (principle or section added), PATCH
  (wording only). A version takes effect when merged to `main`.
- **G2** (Workflow): Until a working `1.0.0-beta` exists, the developer is the only contributor.

## Amendments

- **2.0.0** (2026-11-30, agreed by the developer in #171, takes effect on merge to `main`). Reason: System.ClientModel is
  vendor-neutral, and Microsoft has the same cores for Java and Python, so Forestry uses it instead
  of porting it (developer, 2026-11-30). MAJOR: C0 redefined (built on, not a port); C1 redefined
  (Java and Python's vendor-neutral cores); C2 redefined (upstream gaps, replacing the pipeline's
  positions, which are System.ClientModel's); C3 redefined (retries by Forestry's defaults); S1
  removed (no code is ported); A1 redefined (references System.ClientModel only); Scope and
  Definitions follow.

- **1.0.0** (2026-11-30, agreed by the developer in #171, takes effect on merge to `main`). First
  version, drafted by Claude.

**Version**: 2.0.0 | **Ratified**: 2026-11-30 | **Last Amended**: 2026-11-30
