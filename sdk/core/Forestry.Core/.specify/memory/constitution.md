# Forestry Core Constitution

Rules no design decision may override, for the Core silo (Forestry.Core) only. Each rule names the
spec-kit area it covers (Architecture, Code quality, Security, Documentation, Workflow). Terms are
defined under Definitions. Agreed by the developer in #171 (2026-11-30).

**Scope**: the package `Forestry.Core` in `sdk/core/Forestry.Core/` and its tests: the client
pipeline (options, messages, requests and responses, policies, positions, the retry policy, the
classifier) and the built-in HTTP transport. Out of scope: collecting telemetries into collections
(#141) and partitions (#147); clients and their resources (e.g. ADX); authentication; diagnostics;
SDK engineering (governed by `eng/`).

## Core Principles

### C0. A stated port of System.ClientModel

- **Covers**: Architecture
- **Rule**: The pipeline's public types MUST follow System.ClientModel's names and behaviour. Every
  difference MUST be listed in the README with its reason.
- **Rationale**: Developers who know the Azure SDK understand the pipeline at a glance, and one
  stated source keeps the ports to other languages aligned.
- **Checked by**: The README's table of types and list of differences, reviewed against the public
  API in each spec's review task.

### C1. Portable concepts

- **Covers**: Architecture
- **Rule**: Every public concept MUST have a counterpart in Azure's pipeline for Java
  (`com.azure:azure-core`) or Python (`azure-core`), or be listed in the README as .NET only.
- **Rationale**: Forestry's code is to be ported to Java, Python and other languages; a concept with
  no counterpart there has to be designed again in each port.
- **Checked by**: The counterpart named for each new public type in the spec's data model.

### C2. Calls, tries, transport

- **Covers**: Architecture
- **Rule**: Policies at `PerCall` MUST run once per call, policies at `PerTry` once per try, and
  policies at `BeforeTransport` right before the transport on every try, each in the order added;
  the transport MUST be last and the only place the pipeline does I/O.
- **Rationale**: The positions are the whole contract of a pipeline; a client adds policies
  trusting where they run.
- **Checked by**: Tests counting and ordering policy runs over successful, retried and failed calls.

### C3. Safe retries

- **Covers**: Architecture
- **Rule**: A try MUST be retried only when the classifier calls it retriable, the maximum number of
  retries is not reached, the call is not cancelled, and the request content can be sent again.
  Delays MUST be capped at the maximum delay and honour `Retry-After`.
- **Rationale**: A retry that sends half a body again, ignores cancellation or waits without bound
  is worse than failing.
- **Checked by**: Tests with a mock transport and a replaced `TimeProvider`, never waiting in real
  time.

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
- **Rule**: XML doc comments on every public member. The README states that the pipeline is a port
  of System.ClientModel and credits it, shows a quick start that builds a pipeline and sends a
  request, and every example in it is a test.
- **Rationale**: The README is how a developer understands the pipeline at once; examples that are
  tests cannot drift from the code.
- **Checked by**: The build warns on missing XML docs; a test per README example.

### S0. Credentials stay out of sight

- **Covers**: Security
- **Rule**: Exception messages and anything else the pipeline writes MUST NOT contain the values of
  credential headers (e.g. `Authorization`) or credential query parameters (e.g. a SAS `sig`).
- **Rationale**: Clients will send to storage with tokens and SAS; a leaked one grants access.
- **Checked by**: Tests failing calls with credentials and searching what is written for them.

### S1. Licence kept

- **Covers**: Security
- **Rule**: Code copied from System.ClientModel or Azure.Core MUST keep Microsoft's MIT copyright
  notice in `THIRD-PARTY-NOTICES`.
- **Rationale**: The MIT licence requires it.
- **Checked by**: The developer's review of every pull request that ports code.

## Additional Constraints

- **A0** (Code quality): Targets the SDK's supported target frameworks, as defined in the
  engineering constitution (`eng/.specify/memory/constitution.md`, Definitions).
- **A1** (Architecture): References no other SDK package, and no NuGet package beyond the .NET
  libraries for binary data (`System.Memory.Data`); never System.ClientModel or Azure.Core.
- **A2** (Workflow): Builds follow the SDK's shared engineering (`Directory.Build.props`, `eng/`,
  `doc/dev/`), referenced, not copied.
- **A3** (Code quality): Every test labels its steps `// Arrange`, `// Act`, `// Assert`, and no test
  uses the network: a mock transport, or a local listener for the HTTP transport's own tests. Slow
  tests carry the trait `Category=Performance`, are left out of the default run by the test
  project's `.runsettings`, and gate the end of every user story.

## Definitions

- **Pipeline**: The ordered policies a client sends every message through, ending in the transport.
- **Message**: One request, the response it gets, and what the pipeline needs on the way
  (cancellation, the classifier, per-call policies).
- **Request** and **Response**: What is sent and what comes back over HTTP: method, URI, headers and
  content; status, headers and content.
- **Policy**: One step of the pipeline; it acts on the message and passes it to the next policy.
- **Position**: Where a policy runs: `PerCall`, `PerTry` or `BeforeTransport`.
- **Call** and **Try**: A call is one message sent through the pipeline; a try is one attempt at the
  transport, and a call has one or more tries.
- **Transport**: The last step: sends the request and sets the response.
- **Classifier**: Decides whether a response is an error and whether a try can be retried.
- **Port**: The same design, names and behaviour rewritten here, not a reference to the original.

## Governance

- **G0** (Workflow): The spec-kit markdown is the source of truth and MUST NOT diverge from the code.
  Board features, tasks and bugs are motivators for moving forward: they may diverge from the truth,
  the spec-kit markdown may not.
- **G1** (Workflow): Changing a principle is a deliberate amendment (versioned, dated, with a reason).
  Versions follow MAJOR (principle removed or redefined), MINOR (principle or section added), PATCH
  (wording only). A version takes effect when merged to `main`.
- **G2** (Workflow): Until a working `1.0.0-beta` exists, the developer is the only contributor.

## Amendments

- **1.0.0** (2026-11-30, agreed by the developer in #171, takes effect on merge to `main`). First
  version, drafted by Claude.

**Version**: 1.0.0 | **Ratified**: 2026-11-30 | **Last Amended**: 2026-11-30
