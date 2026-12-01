# Feature Specification: Forestry.Core on System.ClientModel

**Feature Branch**: `core-001-pipeline`

**Created**: 2026-11-30

**Status**: Implemented (2026-11-30; US1 #172, US2 #173, US3 #174)

**Input**: User description: "Forestry.Core spec 001 from issue #171. First drafted as a port of the System.ClientModel pipeline; changed the same day (developer, 2026-11-30): System.ClientModel is a vendor-neutral client SDK infrastructure (which is why OpenAI uses it), so Forestry.Core becomes just a thin package of Forestry-specific pieces on top of System.ClientModel, and the majority of the code disappears. A spec is still needed to make this change and explain why in the README plus how policies can be used. Look on the web and at what OpenAI does for shortcomings in System.ClientModel."

## Driving needs

- **A pipeline turns at an HTTP call** (developer, 2026-11-30): as in the Azure SDK, a client's
  pipeline ends in an HTTP request to a resource; the first client (ADX) uploads collections to Azure
  Blob Storage.
- **No pipeline of Forestry's own** (developer, 2026-11-30): System.ClientModel is vendor-neutral,
  MIT-licensed and maintained by Microsoft; the OpenAI .NET SDK and Azure.Core build on it. Microsoft
  has the same vendor-neutral cores for Java (`io.clientcore:core`) and Python (`corehttp`), so ports
  of Forestry to those languages sit on them too.
- **Understood from the README at once, ready for NuGet** (developer, 2026-11-30): why Forestry
  builds on System.ClientModel, and how a client uses policies, explained in the README; the first
  client can start as soon as this is released.

## What exists today

Found while specifying (code read 2026-11-30), and what this spec changes:

- **A pipeline of Forestry's own, in conversation terms**: `Pipe` runs `Directive`s over an
  `AdjacencyPair` (an `Intention` and its `Answer`) ending in a `Turning`, with an `AnswerAnalyzer`,
  `RetryDirective`, `RetryOptions`, `Delaying`, `Dimension`s (HTTP headers under another name),
  `ConversationContext` (empty) and `AdjacencyPairContext`. About 2,000 lines, all of which
  System.ClientModel already provides under the names the Azure SDK uses. All of it is removed.
- **Bugs found in it** (2026-11-30): the synchronous retry always throws; the retry options are never
  used; the maximum delay is never applied; per-call directives cannot be set. They disappear with
  the code and are not fixed.
- **Tests**: four pipe tests and two skipped ones, an empty `ClientOptionsTests`; removed with the
  code.
- **Not released**: Forestry.Core builds in CI but is not in the release workflow's package list; no
  other SDK package references it.

## What System.ClientModel lacks

Found on the web and in the OpenAI .NET SDK's source (2026-11-30), for the README's list of gaps (C2):

- **The default retry policy does not wait** ([Azure/azure-sdk-for-net#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378),
  open, System.ClientModel 1.17.0 and earlier): `ClientRetryPolicy.Default` is built before its
  default delay is set, so a client that does not set a retry policy retries 408, 429 and 5xx within
  milliseconds. The OpenAI .NET SDK is affected; Azure OpenAI sets its own retry policy and is not.
- **Only `Retry-After`**: the retry delay honours `Retry-After` but not `retry-after-ms` or
  `x-ms-retry-after-ms` (same issue).
- **Every 429 is retried**: including answers that cannot succeed by waiting (e.g. a quota used up);
  a client decides through its classifier or retry policy.
- **No jitter, no cap**: the retry delay (0.8 s doubled per try) is not varied, and a `Retry-After`
  longer than it is waited out however long it is (found in the plan's research, R6).
- **No policy from a delegate**: a policy is always a class with `Process` and `ProcessAsync`; the
  OpenAI .NET SDK writes its own `GenericActionPipelinePolicy` to add headers from a delegate.
- **Retries stack**: an `HttpClient` with its own retry handler, passed to the transport, multiplies
  the pipeline's retries (explained with the `HttpClient` underneath in the plan's research, R13).

Per-send cancellation ([Azure/azure-sdk-for-net#63755](https://github.com/Azure/azure-sdk-for-net/issues/63755))
was listed here first; System.ClientModel 1.17.0 (2026-11-04) added `Send`/`SendAsync` overloads taking a
`CancellationToken`, so it is no longer a gap (plan research, R1).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A client pipeline with Forestry's defaults (Priority: P1)

A client developer creates System.ClientModel's pipeline options, asks Forestry.Core for a pipeline
with Forestry's defaults, and sends requests. The pipeline is System.ClientModel's own; Forestry's
defaults add a retry policy that waits between tries (working around #64378) and a `User-Agent`
naming the Forestry client package and version through System.ClientModel's own `UserAgentPolicy`,
like the Azure and OpenAI SDKs do. The old conversation types are gone.

**Why this priority**: It is what the ADX client starts from; without it the old pipeline stays and
the bug in System.ClientModel's default retry reaches every Forestry client.

**Independent Test**: With a mock transport returning 503 then 201, create a pipeline with Forestry's
defaults, send a request, and check there were two tries with a delay of at least the base delay
between them, and that the request carried Forestry's `User-Agent`.

**Acceptance Scenarios**:

1. **Given** options with no retry policy set, **When** a pipeline is created with Forestry's defaults
   and a call gets 503 twice then 201, **Then** it is tried three times, the tries are spaced by the
   growing delay, and it ends with 201.
2. **Given** options with a retry policy the client set, **When** a pipeline is created with
   Forestry's defaults, **Then** the client's retry policy is kept.
3. **Given** a pipeline with Forestry's defaults, **When** a request is sent, **Then** it carries a
   `User-Agent` naming the Forestry client package and version, with the client's application id
   first when it gives one.
4. **Given** a test showing #64378 (System.ClientModel's default retry without delay), **When** the
   SDK references a fixed System.ClientModel, **Then** the test fails, telling the developer to remove
   the workaround.
5. **Given** the package, **When** its public API is listed, **Then** none of `Pipe`, `ClientOptions`,
   `AdjacencyPair`, `Intention`, `Answer`, `Turning`, `Directive`, `AnswerAnalyzer`, `RetryDirective`,
   `Delaying`, `Dimension` or their companions remains.

---

### User Story 2 - Use policies at each position (Priority: P1)

A client developer adds behaviour to a pipeline with policies: once per call, on every try, or right
before the transport, and for one call only through request options. For simple cases (a header, a
query parameter) a policy can be a delegate rather than a class.

**Why this priority**: Policies are how every Forestry client adds what it needs (headers, partition
metadata later, diagnostics later); the README promises to show how.

**Independent Test**: With a mock transport, build a pipeline with a policy at each position and a
delegate policy, send calls with and without per-call request options, and check where and how often
each ran.

**Acceptance Scenarios**:

1. **Given** a policy per call, one per try and one before the transport, **When** a call succeeds
   after one retry, **Then** the per-call policy ran once and the others twice.
2. **Given** a delegate policy that sets a header, **When** a request is sent, **Then** the header is
   on the request, and the delegate ran at the position it was added at.
3. **Given** request options adding a policy for one call, **When** two calls are sent, **Then** only
   the first ran the policy.
4. **Given** a delegate policy, **When** it fails, **Then** the call fails with its exception, and the
   exception contains no credential values (S0).
5. **Given** every policy example in the README, **When** the tests run, **Then** each runs as a test
   and passes.

---

### User Story 3 - The README explains why, and the package is on the preview feed (Priority: P2)

A developer opens Forestry.Core's README and learns why Forestry builds on System.ClientModel rather
than a pipeline of its own, what Forestry adds, the gaps it works around, and the counterparts in Java
and Python. They add the package from the SDK's preview feed.

**Why this priority**: The README is how people judge the package, and a release makes the first
client possible outside this repository; neither has value before Stories 1 and 2.

**Independent Test**: Read the README against the code; run the release workflow's dry run for
Forestry.Core.

**Acceptance Scenarios**:

1. **Given** the README, **When** a reader looks for what the package is, **Then** the first section
   says Forestry's clients use System.ClientModel's pipeline, links it, and says why (vendor-neutral,
   maintained, the same cores in Java and Python).
2. **Given** the README, **When** a reader looks for the gaps, **Then** each worked-around gap links
   its upstream issue and says when the workaround goes.
3. **Given** the CHANGELOG, **When** a reader of the earlier beta upgrades, **Then** every removed type
   is listed with System.ClientModel's type that replaces it.
4. **Given** the release workflow, **When** Forestry.Core is chosen for the preview feed, **Then** it
   is packed and released; nuget.org stays refused for it. (Amended 2026-12-01: nuget.org is allowed, see FR-014.)

---

### Edge Cases

- A client passes an `HttpClient` with its own retry handler: the README warns that retries stack,
  and Forestry's defaults do not detect it.
- A client sets its own `User-Agent` header on a request: System.ClientModel's `UserAgentPolicy` adds
  its value to it rather than replacing it.
- A delegate policy that does not change the request still passes the message on; a delegate cannot
  stop the pipeline (a class policy can).
- Options already used to create a pipeline (frozen) can create another pipeline with Forestry's
  defaults: Forestry works on a copy and never changes the client's options.
- A `Retry-After` longer than the maximum delay is not waited out: the call ends with that response.

## Requirements *(mandatory)*

### Functional Requirements

**Removing the old pipeline (C0)**

- **FR-001**: Every type of the old pipeline MUST be removed: `Pipe`, `ClientOptions`,
  `AdjacencyPair`, `AdjacencyPairContext`, `ConversationContext`, `Intention` and its type, content
  and dimensions, `Answer` and its typed and dimension forms, `Turning`, `Directive`,
  `TurningDirective`, `RetryDirective`, `RetryOptions`, `Delaying`, `AnswerAnalyzer`, `Dimension`,
  `PipelineDirectivePosition`, `StreamExtensions`; with their tests and test helpers. Nothing is kept
  as an obsolete alias (no release has shipped them).
- **FR-002**: Forestry.Core MUST reference System.ClientModel and no other package (A1), at the
  latest stable version when the plan is made.

**Forestry's defaults**

- **FR-003**: Forestry.Core MUST create a System.ClientModel pipeline from the client's
  `ClientPipelineOptions` and the client's own policies per position, adding Forestry's defaults.
- **FR-004**: Forestry's defaults MUST set a retry policy that waits between tries
  (System.ClientModel's exponential delay, with jitter and a maximum delay added by Forestry,
  honouring `Retry-After`) whenever the options set none, working around #64378; a retry policy the
  client set MUST be kept. The client's options MUST NOT be changed.
- **FR-005**: Forestry's defaults MUST add System.ClientModel's `UserAgentPolicy` per call, naming the
  Forestry client's package and version, after the client's application id when it gives one.
- **FR-006**: Each workaround of a System.ClientModel gap MUST have a test showing the gap in
  System.ClientModel itself, which fails once the gap is fixed upstream (C2).

**Policies**

- **FR-007**: Forestry.Core MUST offer a policy built from a delegate acting on the message, synchronous
  and asynchronous paths both running it, which then passes the message on.
- **FR-008**: The README MUST show, each as a test: a policy per call, per try and before the
  transport; a delegate policy; a policy for one call through request options; and how many times
  each runs on a retried call.
- **FR-009**: Forestry.Core's policies and their failures MUST NOT write the values of credential
  headers or query parameters (S0).

**Documentation and release (D0)**

- **FR-010**: The README MUST open by saying Forestry's clients use System.ClientModel's pipeline,
  link it, and say why; list what Forestry.Core adds; list each gap worked around with its upstream
  issue; and name the counterparts in Java (`io.clientcore:core`) and Python (`corehttp`) (C1).
- **FR-011**: The README MUST warn that an `HttpClient` with its own retry handler stacks retries.
- **FR-012**: Every public member MUST have XML docs; the build MUST warn on any missing.
- **FR-013**: The CHANGELOG MUST list every removed type with System.ClientModel's replacement, as
  breaking changes of the next beta.
- **FR-014**: Forestry.Core MUST be releasable to the preview feed through the release workflow, and
  MUST stay out of the nuget.org list until the ADX client has used it. Amended (developer, 2026-12-01): Forestry.Core goes to nuget.org as `1.0.0-rc.1`, before the ADX client has used it, and is in the release workflow's `NUGET_ORG_PACKAGES`.

**Tests (C4, A3)**

- **FR-015**: Each test MUST check one behaviour, label Arrange, Act and Assert, and use a mock
  transport or a local listener; no test uses the network or waits longer than its retry delays.

### Key Entities

- **Pipeline options** (System.ClientModel's): transport, retry policy, network timeout, application
  id; frozen once used.
- **Forestry's defaults**: Forestry's retry policy, set when the options set none, and System.ClientModel's `UserAgentPolicy` with the client's assembly.
- **Delegate policy**: a policy running a delegate on the message, then passing it on.
- **Gap**: a System.ClientModel defect or missing piece Forestry works around, with its upstream
  issue and a test.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Forestry.Core's own code shrinks to a few hundred lines at most, from about 2,000.
- **SC-002**: A developer who knows the Azure or OpenAI SDK builds a pipeline and adds a policy from
  the README in under 10 minutes, with no Forestry-specific concept beyond the defaults.
- **SC-003**: A Forestry client that sets no retry policy waits at least the base delay between tries
  (System.ClientModel's default does not).
- **SC-004**: Every public type has a stated reason to exist (what System.ClientModel lacks) and a
  counterpart in Java or Python, or is listed as .NET only.
- **SC-005**: Every README example passes as a test; the package builds with no missing-docs warning;
  the default test run finishes in under 10 seconds without network access.
- **SC-006**: A release workflow dry run for Forestry.Core packs it for the preview feed.
- **SC-007**: The ADX client's first story starts from the released preview package without any
  change to Forestry.Core.

## Assumptions

- System.ClientModel's latest stable version is referenced: 1.17.0 (2026-11-04), chosen in the plan.
- Microsoft's Java (`io.clientcore:core`) and Python (`corehttp`) cores are in beta; they are named as
  counterparts, not depended on.
- The package keeps the name Forestry.Core and its version line; the next release is a beta
  (`1.0.0-beta.2`) on the preview feed, not nuget.org. (Amended 2026-12-01: released as `1.0.0-rc.1`,
  to nuget.org too; see FR-014.)
- The `User-Agent` is System.ClientModel's form, `{application id} {assembly}/{version} ({framework};
  {OS})`, with the Forestry client's assembly (e.g. `Forestry.Adx/1.0.0-beta.1`), settled in the plan.
- Adding Forestry.Core to the release workflow's package list is a one-line engineering change made in
  this feature, under the engineering constitution's rules for workflows.
- Whether the Python Chat repository uses `corehttp` and the same names is decided there.
- System.ClientModel's other gaps (`retry-after-ms`, every 429 retried, stacked retries) are
  listed in the README but not worked around until a Forestry client needs it.

## Out of scope

- A pipeline, transport, retry policy or classifier of Forestry's own.
- Collecting telemetries into collections (#141) and partitions (#147): they happen in the client,
  before the pipeline; #141 is revisited after this spec.
- Diagnostics and logging (System.ClientModel's `MessageLoggingPolicy` is available to clients).
- Authentication: System.ClientModel's authentication policies, or Azure's through Azure.Core, decided
  with the ADX client.
- The ADX client itself, and Azurite in tests.
- Publishing Forestry.Core to nuget.org. (Amended 2026-12-01: now in scope; see FR-014.)
