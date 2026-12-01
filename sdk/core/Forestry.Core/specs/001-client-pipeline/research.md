# Research: Forestry.Core on System.ClientModel

Decisions for spec 001 (#171). Each: decision, rationale, alternatives. Findings from reading
System.ClientModel's source (Azure/azure-sdk-for-net, `sdk/core/System.ClientModel`, `main` on
2026-11-30) and the OpenAI .NET SDK's source are marked **Found**.

## R1 - Which System.ClientModel

- **Found**: the latest stable release is **1.17.0 (2026-11-04)**; 1.18.0-beta.1 is unreleased. 1.17.0
  added `ClientPipeline.Send`/`SendAsync` overloads taking a `CancellationToken`, which closes the gap
  of [Azure/azure-sdk-for-net#63755](https://github.com/Azure/azure-sdk-for-net/issues/63755) listed in
  the spec. System.ClientModel targets `$(RequiredTargetFrameworks);net9.0` in the Azure SDK, which
  includes `net10.0`, and brings `System.Memory.Data`, `System.Text.Json` and
  `Microsoft.Extensions.*.Abstractions` with it.
- **Decision**: reference System.ClientModel **1.17.0** through `eng/packaging/Directory.Packages.props`.
  Forestry.Core drops its own `System.Memory.Data` reference (it comes with System.ClientModel). The
  per-send cancellation gap is removed from the README's list; the spec's "What System.ClientModel
  lacks" is corrected.
- **Rationale**: FR-002 (latest stable when the plan is made); A1 (System.ClientModel only; what it
  brings with it is its business).
- **Alternatives considered**: 1.16.0, named in the spec when written (older, without the cancellation
  overloads); 1.18.0-beta.1 (unreleased).

## R2 - What System.ClientModel already has

- **Found**: `ClientPipeline.Create(options)` and `Create(options, perCall, perTry, beforeTransport)`
  (client policies, documented as "should not modify the `ClientPipelineOptions` provided by the
  client user"); `ClientPipelineOptions` with `RetryPolicy`, `Transport`, `NetworkTimeout`,
  `MessageLoggingPolicy`, `ClientLoggingOptions`, `AddPolicy(policy, position)`, `Freeze()`,
  `IsReadOnly` and a public virtual `Clone()` returning an unfrozen copy; `RequestOptions` for one
  call; `ClientRetryPolicy`; `PipelineMessageClassifier`; `HttpClientPipelineTransport`;
  `ApiKeyAuthenticationPolicy`, `BearerTokenPolicy`, `MessageLoggingPolicy`; **`UserAgentPolicy`**;
  `BinaryContent.Create(BinaryData | Stream | model)`; `ClientResult`, `ClientResultException`.
- **Decision**: Forestry.Core re-implements none of these (C0). In particular the `User-Agent` comes
  from System.ClientModel's own `UserAgentPolicy` (R5), not a Forestry policy as the spec assumed.
- **Rationale**: C0.
- **Alternatives considered**: none; C0 rules them out.

## R3 - The retry gap (#64378) and how Forestry works around it

- **Found**: `ClientRetryPolicy.Default` is declared before `DefaultInitialDelay`, so it is built with
  a zero initial delay ([Azure/azure-sdk-for-net#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378),
  open on 2026-11-30, not fixed in 1.17.0). `ClientPipelineOptions.GetClientRetryPolicy()` returns
  `ClientRetryPolicy.Default` whenever `RetryPolicy` is not set and default logging is used, so such a
  pipeline retries without waiting. Any `new ClientRetryPolicy()` gets the 0.8 s delay.
- **Decision**: Forestry's pipeline factory (R4) clones the client's options and, when the clone has no
  `RetryPolicy`, sets Forestry's retry policy (R6), a fresh instance, on the clone. A test shows the gap
  in System.ClientModel itself: a pipeline with `ClientRetryPolicy.Default` and a transport always
  answering 503 makes its 4 tries in under 500 ms; the test fails once #64378 is fixed, telling the
  developer to drop the workaround (C2, FR-006).
- **Rationale**: Cloning honours System.ClientModel's rule that a client does not modify the options
  its user gave it, and lets frozen options be reused for several pipelines.
- **Alternatives considered**: setting `RetryPolicy` on the client's own options (modifies the user's
  options, and fails on frozen ones); reflection on `_initialDelay` (brittle, private).

## R4 - Forestry's pipeline factory

- **Decision**: `public static class ForestryClientPipeline` with
  `Create(ClientPipelineOptions options, Assembly clientAssembly, string? applicationId = null)` and
  `Create(ClientPipelineOptions options, Assembly clientAssembly, string? applicationId,
  ReadOnlySpan<PipelinePolicy> perCallPolicies, ReadOnlySpan<PipelinePolicy> perTryPolicies,
  ReadOnlySpan<PipelinePolicy> beforeTransportPolicies)`. It clones the options, applies Forestry's
  retry default (R3), puts a `UserAgentPolicy(clientAssembly, applicationId)` first among the
  per-call client policies (R5), and calls `ClientPipeline.Create`. The result is System.ClientModel's
  own `ClientPipeline`.
- **Rationale**: FR-003 to FR-005. Mirrors how the OpenAI .NET SDK builds its pipeline (Found:
  `ClientPipeline.Create(options, perCallPolicies: [custom headers incl. User-Agent], perTryPolicies:
  [authentication], beforeTransportPolicies: [])`). A static factory adds no type a client must hold.
- **Alternatives considered**: a `ForestryClientPipelineOptions : ClientPipelineOptions` setting the
  retry policy in its constructor (works only when clients use that subclass; options from elsewhere
  miss the fix); extension methods on `ClientPipelineOptions` (they would modify the options, R3).

## R5 - The User-Agent

- **Found**: `UserAgentPolicy(Assembly callerAssembly, string? applicationId = null)` writes
  `{applicationId} {assembly name}/{informational version without +hash} ({framework}; {OS})`, the
  application id at most 24 characters, using `Headers.Add`. The Azure SDK's own form
  (`azsdk-net-{package}/{version}`) comes from Azure.Core, not System.ClientModel.
- **Decision**: use `UserAgentPolicy` with the **client's** assembly (e.g. `Forestry.Adx/1.0.0-beta.1
  (.NET 10.0.0; Microsoft Windows 10.0.26300)`), so the header names the Forestry package that sent the
  request. The spec's assumed `forestry-net-{package}` form is dropped. A client's own `User-Agent` on
  a request is added to, not replaced, as `Headers.Add` does.
- **Rationale**: C0; the assembly name already says "Forestry".
- **Alternatives considered**: a Forestry `User-Agent` policy with a `forestry-net-` prefix (re-implements
  `UserAgentPolicy`); Forestry.Core's own assembly (names the core, not the client).

## R6 - Forestry's retry policy

- **Found**: `ClientRetryPolicy`'s delay is `0.8 s × 2^(try-1)` (0.8, 1.6, 3.2 s for 3 retries) with
  **no jitter** and **no maximum**: a `Retry-After` longer than the computed delay is used as it is,
  however long. `GetNextDelay`, `ShouldRetry`, `Wait` and `WaitAsync` are `protected virtual`; the
  `Retry-After` parser is internal. `BinaryContent.Create(Stream)` refuses a stream that cannot seek and
  seeks back to its origin before each try, so content made by System.ClientModel can always be sent
  again.
- **Decision**: `public class ForestryRetryPolicy : ClientRetryPolicy` with
  `ForestryRetryPolicy(int maxRetries = 3, TimeSpan? maxDelay = null, TimeProvider? timeProvider = null)`:
  - `GetNextDelay`: System.ClientModel's delay; when the response has no `Retry-After`, varied by
    jitter (×0.8 to ×1.2, as Azure.Core does); capped at `maxDelay` (default 1 minute).
  - `ShouldRetry`: System.ClientModel's decision, except **no retry when `Retry-After` asks for longer
    than `maxDelay`**: retrying earlier than the resource asked would fail again, so the response is
    returned (or raised) instead.
  - `Wait`/`WaitAsync`: delays through the `TimeProvider` (default `TimeProvider.System`), so tests
    use a fake clock.
  - `Retry-After` read by Forestry.Core itself (seconds, or an HTTP date relative to the
    `TimeProvider`'s now; a date in the past means no wait; an unreadable value is ignored).
- **Rationale**: C3 (growing, capped, `Retry-After`, cancellation; content resendable through
  `BinaryContent`); FR-004; SC-005 (no real waiting in tests). A subclass extends System.ClientModel's
  policy rather than re-implementing it (C0).
- **Alternatives considered**: capping `Retry-After` and retrying early (the resource said not to);
  no cap (C3 requires one); a policy of Forestry's own (C0).
- **Agreed** by the developer with the plan (2026-11-30): the "no retry beyond `maxDelay`" rule and the jitter range.

## R7 - The delegate policy

- **Found**: the OpenAI .NET SDK writes `GenericActionPipelinePolicy` (an `Action<PipelineMessage>`
  run before passing the message on) for its custom headers. System.ClientModel has no such type.
- **Decision**: `public sealed class ActionPipelinePolicy : PipelinePolicy` taking an
  `Action<PipelineMessage>`, run on the message in both `Process` and `ProcessAsync`, then
  `ProcessNext`/`ProcessNextAsync`. An exception from the action ends the call with that exception.
- **Rationale**: FR-007; the simplest form that covers a header or query parameter.
- **Alternatives considered**: also a `Func<PipelineMessage, ValueTask>` for async work (no current
  need; a class policy covers it); an action after the transport too (no current need).

## R8 - Tests without network or waiting

- **Decision**: a test helper transport: `HttpClientPipelineTransport` over an `HttpClient` with a
  scripted `HttpMessageHandler` (statuses, headers and bodies per try, requests recorded). Fake time
  through `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`), a test-only package added to
  `eng/packaging/Directory.Packages.props`. The only test measuring real time is the gap test of R3,
  which takes milliseconds while the gap exists.
- **Rationale**: A3 (no network, Arrange/Act/Assert); SC-005 (under 10 seconds). System.ClientModel
  ships no public mock transport.
- **Alternatives considered**: a `PipelineTransport` subclass of the tests' own (needs
  `PipelineRequest`/`PipelineResponse` subclasses too; the handler route is shorter and exercises the
  real transport); a local listener (slower; kept for nothing in this spec).

## R9 - Removing the old pipeline

- **Decision**: delete every file under `src/` except the project file, and every file under `test/`
  except the test project file; the project's description changes to "Forestry-specific pieces on top
  of System.ClientModel's client pipeline"; version `1.0.0-beta.2`. Namespace stays `Forestry.Core`.
- **Found**: no SDK project references Forestry.Core (checked 2026-11-30), so nothing else breaks.
- **Rationale**: FR-001, SC-001.
- **Alternatives considered**: `[Obsolete]` aliases (no release ever shipped the old types).

## R10 - "Policy" now means two things

- **Found**: Forestry.Serialization calls its per-value rules *policies* (`DefinitionPolicy`,
  `EnumerationPolicy`), and the SDK README's "Big data clients" says "Directives and policies" to tell
  the pipeline's steps from them. With System.ClientModel, the pipeline's steps are policies too.
- **Decision**: write **pipeline policies** (System.ClientModel's) and **deserialization policies**
  (Forestry.Serialization's) wherever both could be meant. The SDK README's "Big data clients",
  Forestry.StanForD.Harvesting's, Forestry.Parquet's and Forestry.Biometria's READMEs replace
  "directive" with "pipeline policy" and "chunk" stays as each README has it (#141 renames chunks to
  collections). No type is renamed.
- **Rationale**: D0; a reader must not confuse a per-value rule with a per-call step.
- **Alternatives considered**: keeping "directive" for Forestry's pipeline steps (contradicts C0's
  names); renaming the deserialization policies (out of scope, breaking).

## R11 - README

- **Decision**: Forestry.Core's README, in this order: what it is (Forestry's clients use
  System.ClientModel's pipeline; why: vendor-neutral, MIT, maintained by Microsoft, the OpenAI and Azure
  SDKs build on it, the same cores in Java `io.clientcore:core` and Python `corehttp`); a quick start
  (`ForestryClientPipeline.Create`, a message, `SendAsync`); what Forestry adds (retry default,
  `User-Agent`, `ActionPipelinePolicy`) with the Java and Python counterpart of each; pipeline policies
  per position, per call (`RequestOptions`), and how often each runs on a retried call; System.ClientModel's
  gaps (#64378 worked around; `retry-after-ms`, every 429 retried, stacked `HttpClient` retries listed, the last shown as in R13);
  the earlier pipeline (one line, the CHANGELOG). Every code block is a test in `ReadmeTests`.
- **Rationale**: FR-008, FR-010, FR-011; D0; C1.

## R12 - Release workflow

- **Found** (while writing the tasks, 2026-11-30): a package is packed only when its `Directory.Build.props`
  sets `IsShippingLibrary` (`eng/Directory.Build.Common.props`) and CI's `pack` matrix lists it; Forestry.Core
  has neither (CI only builds and tests it).
- **Decision**: set `IsShippingLibrary` in Forestry.Core's `Directory.Build.props`; add it to CI's `pack`
  matrix in `.github/workflows/ci.yml`; add `Forestry.Core` to `.github/workflows/release.yml`'s package
  choices and its folder case (`sdk/core/Forestry.Core`); `NUGET_ORG_PACKAGES` unchanged, so nuget.org stays refused. CHANGELOG
  `1.0.0-beta.2 (Unreleased)`: every removed type with its System.ClientModel replacement; the date is
  set when released.
- **Rationale**: FR-013, FR-014; the eng constitution governs workflow edits (a two-line change).
- **Amended** (developer, 2026-12-01): Forestry.Core is released to nuget.org as `1.0.0-rc.1` before
  the ADX client has used it; `Forestry.Core` joins `NUGET_ORG_PACKAGES` (a folded YAML string, split on
  whitespace by the resolve step), in its own pull request as the workflow asks (eng spec 002 R10a).
- **Alternatives considered**: releasing later, separately (the ADX client needs the package).

## R13 - Retries stack

- **Found**: System.ClientModel's transport (`HttpClientPipelineTransport`) sends through an
  `HttpClient`, and a client may pass its own. An `HttpClient` can carry `DelegatingHandler`s, and a
  common one retries: in ASP.NET apps, `IHttpClientFactory` with `AddStandardResilienceHandler()`
  (Microsoft.Extensions.Http.Resilience) or a Polly policy gives every `HttpClient` its own retries.
  The pipeline cannot see inside the `HttpClient`: to its retry policy, one call to the transport is one
  try, however many attempts the handler made underneath.

  ```text
  ClientPipeline
    PerCall policies
    ClientRetryPolicy        <- layer 1: the pipeline retries (3 retries = up to 4 tries)
      PerTry policies
      BeforeTransport policies
      HttpClientPipelineTransport
        HttpClient
          retry handler      <- layer 2: the HttpClient retries too (e.g. 3 retries = up to 4 tries)
            the network
  ```

  With Blob Storage answering 503: the pipeline's try 1 calls `HttpClient.SendAsync`; the handler sends,
  gets 503, waits and retries up to 3 times, then returns the last 503. The pipeline sees one failed
  try, waits, and makes try 2, where the handler again makes up to 4 attempts. One call makes up to
  **4 × 4 = 16 requests** instead of 4: the attempts multiply rather than add.
- **Why it matters**:
  - **Load**: retries are meant to back off and give a struggling resource room; 16 requests per call
    from every client node can keep a throttled storage account throttled.
  - **Time**: the handler's backoff runs inside each of the pipeline's tries, so a call takes far longer
    to fail than either layer's settings suggest.
  - **Timeouts**: the pipeline's `NetworkTimeout` (100 s by default) applies per try, while inside it the
    handler spends time on its own retries; the timeout fires where neither layer expects.
  - **Big bodies**: for the ADX client a request body is a whole collection, so it may be uploaded up to
    16 times.
  - **Hidden attempts**: the pipeline's retry count and logs say 4 tries while the resource saw 16.
- **Decision**: one layer owns retries, and the README says so (FR-011) with the diagram above and the
  two choices: the pipeline retries (Forestry's default; pass an `HttpClient` without a retry handler),
  or the `HttpClient` retries (set `options.RetryPolicy = new ClientRetryPolicy(maxRetries: 0)`; Forestry
  keeps a retry policy the client set, so the zero sticks). Nothing detects stacked retries in code.
- **Rationale**: C3 (a growing, bounded number of tries); the developer understood the problem once it
  was shown with the `HttpClient` underneath (2026-11-30), so the README shows it the same way.
- **Alternatives considered**: detecting a retry handler in the `HttpClient` (its handlers are not
  visible from outside); refusing an `HttpClient` passed in (clients need their own, e.g. for proxies).

## R14 - Corrections to the spec

The spec is corrected to match R1, R2, R5 and R6 (G0): System.ClientModel 1.17.0; per-send
cancellation no longer a gap; the `User-Agent` from System.ClientModel's `UserAgentPolicy` with the
client's assembly; System.ClientModel's retry has no jitter and no cap, which Forestry's retry policy
adds; options are cloned, so frozen options can be used.
