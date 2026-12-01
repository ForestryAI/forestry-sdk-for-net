---

description: "Task list for Forestry.Core on System.ClientModel (Core spec 001)"
---

# Tasks: Forestry.Core on System.ClientModel

**Input**: Design documents from `specs/001-client-pipeline/` (plan.md, spec.md, research.md R1-R14,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 2.0.0.

**Prerequisites**: the plan agreed by the developer (2026-11-30, 91b1f39); these tasks agreed the same day.

**Board**: feature #171; story issues #172 (US1), #173 (US2), #174 (US3), each with its review gate.

**Tests**: Required (constitution C4). In every story phase: test shells first, one per acceptance
scenario, contract row or edge case; then a **test review gate** (the developer reviews the shells
before any code); then implementation. A story's shells may not compile until its implementation
declares the surface they call (accepted in the other silos).

- **Where tests live** (plan): `test/SystemClientModelGapTests.cs`, `test/ForestryClientPipelineTests.cs`,
  `test/ForestryRetryPolicyTests.cs`, `test/PipelinePolicyTests.cs`, `test/ReadmeTests.cs`; shared helpers
  in `test/Fixtures/`. The file a task names is where its tests go.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A3) and checks one behaviour.
- **No network** (A3): requests go to `Fixtures/ScriptedHandler.cs` behind System.ClientModel's
  `HttpClientPipelineTransport` (R8).
- **Time in tests**: `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing). The real clock only
  where Forestry's defaults are under test, since `ForestryClientPipeline.Create` takes no clock: the gap
  test (T008, milliseconds) and the three pipeline tests that retry once (T009, T010, T012's frozen
  options), each waiting one real delay of under a second.
- **Every commit builds** except between a story's shells and its implementation.

**Organization**: Phases by user story in priority order: US1, US2 (P1), then US3 (P2). US2 needs US1
(`ForestryClientPipeline` for client policies); US3 needs US1 and US2 (it documents them).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US3)
- Paths are relative to `sdk/core/Forestry.Core/` unless they start at the repository root
  (`.github/`, `eng/`, `README.md`, `sdk/`)

## Not in this slice

- Collecting (#141), partitions (#147), diagnostics, authentication, the ADX client.
- Working around System.ClientModel's other gaps (`retry-after-ms`, every 429 retried, stacked retries):
  listed in the README only.
- Publishing Forestry.Core to nuget.org (amended 2026-12-01: released there as `1.0.0-rc.1`, after this
  slice merged; see FR-014).

---

## Phase 0: Confirmation and setup

- [x] T001 Developer confirms research R1-R14 (C5); any change goes into research.md, data-model.md and the contract first (2026-11-30: the plan agreed, including R6's rule that a `Retry-After` above the maximum delay ends the call)
- [x] T002 Post story issues on the board under #171 (US1, US2, US3), each standing alone for architects and project managers: the story's goal, its Architecture (decisions and research items it rests on), its tasks as a checklist synced with this file, and its review gate (2026-11-30: #172, #173, #174)
- [x] T003 [P] Package versions in `eng/packaging/Directory.Packages.props` (R1, R8): `System.ClientModel` `1.17.0`; `Microsoft.Extensions.TimeProvider.Testing` at its latest stable `10.x` (tests only) (2026-11-30: System.ClientModel 1.17.0 in a new "Client pipeline" group; Microsoft.Extensions.TimeProvider.Testing 10.11.1 beside the other test-only versions in `eng/packaging/Directory.Support.Packages.props`, which `Directory.Packages.props` imports)
- [x] T004 Project file `src/Forestry.Core.csproj` (R1, R9, A1): replace the `System.Memory.Data` reference with `System.ClientModel`; `<Description>` "Forestry-specific pieces on top of System.ClientModel's client pipeline: defaults, a retry policy with jitter and a maximum delay, and a pipeline policy from a delegate"; `<Version>1.0.0-beta.2</Version>`; `<PackageTags>` `Forestry Core Pipeline System.ClientModel`; the old code still builds (System.ClientModel brings `BinaryData`) (2026-11-30: done; the old code builds and its tests pass on System.ClientModel)
- [x] T005 [P] Test project `test/Forestry.Core.Tests.csproj`: a `PackageReference` to `Microsoft.Extensions.TimeProvider.Testing`; `test/Forestry.Core.Tests.runsettings` (`Category!=Performance`) copied from `../../serialization/Forestry.Serialization/test/` and set as `<RunSettingsFilePath>` (A3) (2026-11-30: done)
- [x] T006 [P] `test/Fixtures/ScriptedHandler.cs` (R8): an `HttpMessageHandler` answering each send from a script, in order: a status with optional headers (e.g. `Retry-After`) and body, or an exception to throw (e.g. `HttpRequestException`); the last entry repeats when the script runs out; it records every request (method, URI, headers, body bytes) and counts sends; a factory `ScriptedHandler.CreateOptions(params ScriptStep[] steps)` returning `ClientPipelineOptions` whose `Transport` is `new HttpClientPipelineTransport(new HttpClient(handler))`, and the handler for inspection (2026-11-30: done; `ScriptStep.Answer(status, headers…)` and `ScriptStep.Throw(exception)`; the sync `Send` path answers too, for `pipeline.Send`; headers recorded raw (`NonValidated`), so the `User-Agent` reads as sent)
- [x] T007 [P] `test/Fixtures/RecordingPolicy.cs`: a `PipelinePolicy` appending its name to a shared `List<string>` each time it runs, then passing the message on, sync and async; and `RecordingRetryPolicy : ForestryRetryPolicy` recording each delay passed to `WaitAsync`/`Wait` before calling the base (used by US1 and US2) (2026-11-30: `RecordingPolicy` done, plus `Fixtures/FakeClock.cs` advancing a `FakeTimeProvider` in 100 ms steps until the work completes; `RecordingRetryPolicy` moves to the US1 shells (T015), since it derives from `ForestryRetryPolicy` and would break the setup commit's build)

---

## Phase 1: User Story 1 - A client pipeline with Forestry's defaults (Priority: P1) 🎯 MVP (#172)

**Goal**: The old pipeline removed; `ForestryClientPipeline.Create` building System.ClientModel's
pipeline with `ForestryRetryPolicy` when none is set (#64378) and System.ClientModel's `UserAgentPolicy`
with the client's assembly; `ForestryRetryPolicy` with jitter, a maximum delay, `Retry-After` and a
`TimeProvider` (R3-R6, R9).

**Independent Test**: With a scripted transport returning 503 then 201, a pipeline from Forestry's
defaults tries twice, spaced at least the base delay × 0.8, and the request carries the client's
`User-Agent`; with a fake clock, `ForestryRetryPolicy`'s delays grow, vary and stay capped (quickstart 1-3).

### Test shells for User Story 1 ⚠️

- [x] T008 [P] [US1] The gap in `test/SystemClientModelGapTests.cs` (R3, C2, FR-006, US1-4): a pipeline from `ClientPipeline.Create(options)` with no `RetryPolicy` set (so `ClientRetryPolicy.Default`) and a script always answering 503 makes 4 sends in under 500 ms; the assertion message says "System.ClientModel fixed Azure/azure-sdk-for-net#64378: remove ForestryClientPipeline's retry workaround (C2)" (2026-11-30: passes against System.ClientModel 1.17.0: 4 tries in about 40 ms, so the gap is real)
- [x] T009 [P] [US1] Retry default in `test/ForestryClientPipelineTests.cs` (R3, FR-004, US1-1): options with no `RetryPolicy`, script 503 then 201, `ForestryClientPipeline.Create(options, typeof(ForestryClientPipelineTests).Assembly)`: 2 sends, the response 201 (2026-11-30: done)
- [x] T010 [P] [US1] Retry spacing in `test/ForestryClientPipelineTests.cs` (R3, SC-003): as T009, timing the two sends on the real clock: at least 0.64 s apart (0.8 s × 0.8); the only Forestry test on the real clock (2026-11-30: the whole send is timed; one retry, so one wait)
- [x] T011 [P] [US1] The client's retry policy kept in `test/ForestryClientPipelineTests.cs` (FR-004, US1-2): `options.RetryPolicy = new ClientRetryPolicy(maxRetries: 0)`, script 503: 1 send (2026-11-30: done)
- [x] T012 [P] [US1] Options never changed in `test/ForestryClientPipelineTests.cs` (R3, FR-004, edge case): after `Create`, the client's `options.RetryPolicy` is still null and `options.IsReadOnly` false; options already frozen by `ClientPipeline.Create(options)` still create a Forestry pipeline that retries (2026-11-30: two tests: options unchanged, and frozen options)
- [x] T013 [P] [US1] User-Agent in `test/ForestryClientPipelineTests.cs` (R5, FR-005, US1-3): without an application id the request's `User-Agent` starts with `Forestry.Core.Tests/` and contains `(` (framework and OS); with `applicationId: "adx-poc"` it starts with `adx-poc Forestry.Core.Tests/`; an application id of 25 characters throws `ArgumentOutOfRangeException` (System.ClientModel's limit: "at most 24 characters") (2026-11-30: three tests)
- [x] T014 [P] [US1] Nothing old remains in `test/ForestryClientPipelineTests.cs` (FR-001, US1-5, SC-001): the exported types of the `Forestry.Core` assembly are exactly `ForestryClientPipeline`, `ForestryRetryPolicy` and `ActionPipelinePolicy` (2026-11-30: done)
- [x] T015 [P] [US1] Delays in `test/ForestryRetryPolicyTests.cs` (R6, C3, FR-004): `RecordingRetryPolicy` with a `FakeTimeProvider` as `options.RetryPolicy`, script 503, 503, 201, sent with `SendAsync` while the test advances the fake clock: 3 sends, the response 201; delay 1 in [0.64 s, 0.96 s), delay 2 in [1.28 s, 1.92 s) ("× a random factor in [0.8, 1.2)") (2026-11-30: `Fixtures/RecordingRetryPolicy.cs` added here (T007); `Fixtures/PipelineMessages.cs` gives every test the same `PUT` of a small body)
- [x] T016 [P] [US1] Maximum retries and statuses in `test/ForestryRetryPolicyTests.cs` (R6): script always 503 → 4 sends (`maxRetries` default 3), the last response 503 returned; theory over 400 and 404 → 1 send; an `HttpRequestException` then 201 → 2 sends, 201 (2026-11-30: three tests)
- [x] T017 [P] [US1] Maximum delay in `test/ForestryRetryPolicyTests.cs` (R6, C3): `maxDelay: TimeSpan.FromSeconds(1)`, `maxRetries: 5`, script always 503: every recorded delay ≤ 1 s (2026-11-30: done)
- [x] T018 [P] [US1] `Retry-After` in `test/ForestryRetryPolicyTests.cs` (R6, edge cases): 429 with `Retry-After: 2` then 201 → delay exactly 2 s (no jitter); 429 with `Retry-After: 120` and the default `maxDelay` of 1 minute → 1 send, the 429 returned ("above `MaxDelay` the call is not retried"); an HTTP date 1 minute before the fake clock's now → the computed delay; `Retry-After: soon` → the computed delay (2026-11-30: three tests; the past date and the unreadable value as one theory)
- [x] T019 [P] [US1] Cancellation in `test/ForestryRetryPolicyTests.cs` (R6, C3): script 503 then 201, the token cancelled while the policy waits → `OperationCanceledException`, 1 send (2026-11-30: cancelled through 1.17.0's `SendAsync(message, cancellationToken)`)
- [x] T020 [P] [US1] Synchronous send in `test/ForestryRetryPolicyTests.cs` (R6): `pipeline.Send` on a background task, script 503 then 201, the test advancing the fake clock: 2 sends, 201 (the wait goes through the `TimeProvider`) (2026-11-30: done)
- [x] T021 [P] [US1] Validation in `test/ForestryRetryPolicyTests.cs` (data model): `maxRetries: -1` and `maxDelay: TimeSpan.Zero` each throw `ArgumentOutOfRangeException` naming the parameter ("`MaxRetries` ≥ 0; `MaxDelay` > 0"); defaults: `MaxDelay` 1 minute, `TimeProvider` is `TimeProvider.System` (2026-11-30: three tests)

### Review gate

- [x] T022 [US1] **Test review gate**: the developer reviews T006-T021 on the board (#172) and closes the review before T023 (C4) (developer, 2026-11-30: passed with no changes)

### Implementation for User Story 1

- [x] T023 [US1] `ForestryRetryPolicy` in `src/ForestryRetryPolicy.cs` (R6, data model, contract): constructor `(int maxRetries = 3, TimeSpan? maxDelay = null, TimeProvider? timeProvider = null)` passing `maxRetries` to `ClientRetryPolicy`, validating as T021; `MaxDelay`, `TimeProvider`; `GetNextDelay`: `base.GetNextDelay`, × `Random.Shared` factor in [0.8, 1.2) when the response has no `Retry-After`, capped at `MaxDelay`; `ShouldRetry`: `base.ShouldRetry`, false when the response's `Retry-After` exceeds `MaxDelay`; `WaitAsync`: `Task.Delay(time, TimeProvider, cancellationToken)`; `Wait`: the same, blocking; an internal `TryGetRetryAfter(PipelineResponse, TimeProvider, out TimeSpan)` reading seconds or an HTTP date (a date in the past gives zero; unreadable gives false); XML docs naming #64378 and C3 (2026-11-30: done; whether a delay is the resource's `Retry-After` (no jitter) is told by comparing System.ClientModel's delay with Forestry's own reading of the header, since System.ClientModel's parser is internal and reads dates against the real clock)
- [x] T024 [US1] `ForestryClientPipeline` in `src/ForestryClientPipeline.cs` (R3-R5, contract): both `Create` overloads; `options.Clone()`, the clone's `RetryPolicy ??= new ForestryRetryPolicy()`; a per-call array of `new UserAgentPolicy(clientAssembly, applicationId)` followed by the client's per-call policies; `ClientPipeline.Create(clone, perCall, perTry, beforeTransport)`; null options or assembly → `ArgumentNullException`; XML docs explaining the workaround with the link to Azure/azure-sdk-for-net#64378 and when it goes (C2) (2026-11-30: done)
- [x] T025 [US1] Delete the old pipeline (R9, FR-001): `src/AdjacencyPair.cs`, `src/AdjacencyPairContext.cs`, `src/Answer.cs`, `src/Answer.OfType.cs`, `src/AnswerAnalyzer.cs`, `src/AnswerDimensions.cs`, `src/ClientOptions.cs`, `src/ConversationContext.cs`, `src/Delaying.cs`, `src/Dimension.cs`, `src/Intention.cs`, `src/IntentionContent.cs`, `src/IntentionDimensions.cs`, `src/IntentionType.cs`, `src/IntentionType.Defaults.cs`, `src/NullableAnswer.OfType.cs`, `src/PipelineDirectivePosition.cs`, `src/RetryOptions.cs`, `src/StreamExtensions.cs`, `src/Turning.cs`, `src/Pipeline/` (all five files); and `test/ClientOptionsTests.cs`, `test/Dimensions.cs`, `test/IntentionContentTests.cs`, `test/PipeTests.cs`, `test/TestingAnswer.cs`, `test/TestingClientOptions.cs`, `test/TestingDirective.cs`, `test/TestingIntention.cs`, `test/TestingTurning.cs` (2026-11-30: done; `src/` holds only `ForestryClientPipeline.cs` and `ForestryRetryPolicy.cs` until US2 adds `ActionPipelinePolicy.cs`)
- [x] T026 [US1] Run `dotnet test Forestry.Core.slnx`: T008-T021 pass, under 10 seconds, 0 build warnings (XML docs on every public member, D0) (2026-11-30: 24 of 25 tests pass in about 2 seconds, five runs in a row; 0 warnings in Debug and Release. T014 fails as expected until T034: it lists `ActionPipelinePolicy`, which US2 adds)

**Checkpoint**: Forestry.Core is System.ClientModel plus Forestry's defaults; the old pipeline is gone.

---

## Phase 2: User Story 2 - Use policies at each position (Priority: P1) (#173)

**Goal**: Pipeline policies per call, per try, before the transport and for one call, shown and
tested; `ActionPipelinePolicy` for simple cases (R7).

**Independent Test**: With a scripted transport, a policy at each position and a delegate policy run
where and how often expected on a retried call; a per-call policy runs for its call only (quickstart 1).

### Test shells for User Story 2 ⚠️

- [x] T027 [P] [US2] Positions in `test/PipelinePolicyTests.cs` (US2-1, FR-008): `RecordingPolicy`s `call`, `try` and `before` added through `options.AddPolicy` at `PerCall`, `PerTry` and `BeforeTransport`, script 503 then 201 with a `FakeTimeProvider` retry policy: the record is `call, try, before, try, before`; two policies at one position run in the order added (2026-11-30: two tests; both pass already, as they hold System.ClientModel's own order)
- [x] T028 [P] [US2] Client policies in `test/PipelinePolicyTests.cs` (R4, contract): policies passed to `ForestryClientPipeline.Create`'s spans run at their positions, the per-call ones after the `User-Agent` is set and before the options' own per-call policies (System.ClientModel's order: client's, then user's) (2026-11-30: the client's per-call policy is an `ActionPipelinePolicy` recording whether the `User-Agent` is already set)
- [x] T029 [P] [US2] One call in `test/PipelinePolicyTests.cs` (US2-3, FR-008): `RequestOptions` with `AddPolicy(recording, PipelinePosition.PerTry)` applied to one message (`message.Apply(requestOptions)`); two messages sent: only the first recorded (2026-11-30: passes already, System.ClientModel's `RequestOptions`)
- [x] T030 [P] [US2] `ActionPipelinePolicy` in `test/PipelinePolicyTests.cs` (R7, US2-2, data model): an action setting `x-forestry-test: 1` → the recorded request has the header, with `Send` and with `SendAsync`; at `PerTry` on a retried call it ran twice; `new ActionPipelinePolicy(null!)` → `ArgumentNullException` ("the `Action<PipelineMessage>` (required, not null)") (2026-11-30: three tests; the header as a theory over sync and async)
- [x] T031 [P] [US2] Failing action in `test/PipelinePolicyTests.cs` (R7, US2-4): an action throwing `InvalidOperationException("boom")` → the same exception instance reaches the caller, 0 sends (2026-11-30: done)
- [x] T032 [P] [US2] Credentials in `test/PipelinePolicyTests.cs` (S0, FR-009, US2-4): a request with `Authorization: Bearer secret-token-123` to `https://example.blob.core.windows.net/c/b?sig=secret-sig-456`, failing through each Forestry path (the action throwing; a script of `HttpRequestException` past the maximum retries; `ForestryRetryPolicy` and `ActionPipelinePolicy` constructed with invalid arguments): no exception's `ToString()` contains `secret-token-123` or `secret-sig-456` (2026-11-30: three tests: a failing action, retries running out on `HttpRequestException`, and the constructors' refusals)

### Review gate

- [x] T033 [US2] **Test review gate**: the developer reviews T027-T032 on the board (#173) before T034 (C4) (developer, 2026-11-30: passed with no changes)

### Implementation for User Story 2

- [x] T034 [US2] `ActionPipelinePolicy` in `src/ActionPipelinePolicy.cs` (R7, contract): `sealed`, constructor taking `Action<PipelineMessage>` (null → `ArgumentNullException`); `Process` runs the action then `ProcessNext`; `ProcessAsync` runs the action then `ProcessNextAsync`; XML docs naming the gap (the OpenAI .NET SDK's `GenericActionPipelinePolicy`) and that a class policy is needed to stop the pipeline (2026-11-30: done)
- [x] T035 [US2] Run `dotnet test Forestry.Core.slnx`: T008-T032 pass, 0 build warnings (2026-11-30: all 37 tests pass in about 2 seconds, five runs in a row, US1's T014 included now that `ActionPipelinePolicy` exists; 0 warnings in Debug and Release)

**Checkpoint**: Clients can add behaviour at any position, for all calls or one.

---

## Phase 3: User Story 3 - The README explains why, and the package is on the preview feed (Priority: P2) (#174)

**Goal**: Forestry.Core's README per R11 with every example a test; the SDK's other READMEs say
"pipeline policy" (R10); Forestry.Core packed and releasable to the preview feed (R12).

**Independent Test**: `ReadmeTests` pass with the README's examples word for word; a release dry run
packs Forestry.Core (quickstart 4-5).

### Test shells for User Story 3 ⚠️

- [x] T036 [P] [US3] README examples in `test/ReadmeTests.cs` (R11, FR-008, FR-010, FR-011, SC-005), each a test whose body between `// README:` and `// END README` markers is what the README shows, against `ScriptedHandler` instead of a real URI: (1) quick start: `ForestryClientPipeline.Create`, `CreateMessage`, method, URI, `BinaryContent.Create(BinaryData.FromString(...))`, `SendAsync`, the status read; (2) a policy at each position through `options.AddPolicy`; (3) a policy for one call through `RequestOptions`; (4) an `ActionPipelinePolicy` setting a header; (5) stacked retries avoided: `options.RetryPolicy = new ClientRetryPolicy(maxRetries: 0)` with an `HttpClient` that retries itself (a handler retrying once), giving 2 sends instead of 4; (6) `ForestryRetryPolicy` with its own `maxDelay` (2026-11-30: `test/ReadmeTests.cs`; `Fixtures/RetryingHandler.cs` retries a server error once inside the `HttpClient`, for (5); the six examples pass already, since US1 and US2 built what they show; they use Blob Storage's own headers (`x-ms-version`, `x-ms-date`, `x-ms-client-request-id`, `x-ms-blob-type`, `x-ms-meta-*`))
- [x] T037 [P] [US3] README matches its tests in `test/ReadmeTests.cs` (D0): a test reading `README.md` (copied to the test output) and checking that each `// README:` region's text appears in it verbatim, as Raindrop's README test does (2026-11-30: fails until T039 writes the README. First read `README.md` and the test file through `[CallerFilePath]`, which failed in CI on #175: deterministic builds map source paths to `/_/`; both are now copied to `Readme/` in the test output, as this task first said, and pass with `-p:ContinuousIntegrationBuild=true` locally)

### Review gate

- [x] T038 [US3] **Test review gate**: the developer reviews T036-T037 and the README outline (sections of T039) on the board (#174) before T039 (C4) (developer, 2026-11-30: passed with no changes: the six examples and the eight-section outline posted on #174)

### Implementation for User Story 3

- [x] T039 [US3] `README.md` rewritten (R11, R13, FR-010, FR-011): what Forestry.Core is (Forestry's clients use System.ClientModel's pipeline; why: vendor-neutral, MIT, maintained by Microsoft, the OpenAI and Azure SDKs build on it, the same cores in Java `io.clientcore:core` and Python `corehttp`, both in beta); the quick start; what Forestry adds (the retry default and why, the `User-Agent`, `ActionPipelinePolicy`), each with its Java and Python counterpart (data model); pipeline policies per position, per call, and how often each runs on a retried call; "pipeline policies" vs "deserialization policies" (R10); System.ClientModel's gaps: #64378 worked around (link, the gap test, when the workaround goes), `retry-after-ms`, every 429 retried, and stacked retries with R13's diagram of the `HttpClient` under the pipeline, the 4 × 4 = 16 example and the two ways to keep one layer; the earlier pipeline (one line and the CHANGELOG); every example verbatim from T036 (2026-11-30: written to the outline; T037 passes, so every example is in the README as tested)
- [x] T040 [P] [US3] `CHANGELOG.md`: a `1.0.0-beta.2 (Unreleased)` entry; Breaking Changes: every removed type with its System.ClientModel replacement (data model's table); Features Added: `ForestryClientPipeline`, `ForestryRetryPolicy`, `ActionPipelinePolicy`; the date set at release (R12, FR-013) (2026-11-30: done; the earlier `1.0.0-beta.1` heading, never released, left as it was)
- [x] T041 [P] [US3] Shipping (R12, FR-014): `Directory.Build.props` sets `<IsShippingLibrary>true</IsShippingLibrary>` as Raindrop's does; `.github/workflows/ci.yml`: Forestry.Core added to the `pack` matrix, and the build matrix's comment "Checked but not released (spec 001)" replaced; `.github/workflows/release.yml`: `Forestry.Core` in the package choices and `Forestry.Core) folder=sdk/core/Forestry.Core ;;` in the folder case; `NUGET_ORG_PACKAGES` unchanged (2026-11-30: done)
- [x] T042 [P] [US3] SDK README `README.md` (repository root) (R10): "Big data clients" says "pipeline policies" (System.ClientModel's) where it says "directives", and "deserialization policies" where both could be meant; the package table's Forestry.Core row: "Forestry-specific pieces on top of System.ClientModel's client pipeline"; "chunk" left as it is (#141) (2026-11-30: "Big data clients" now has collecting per chunk before the pipeline (#141, #147) and the pipeline per call, rather than only swapping the word, since #171's Architecture puts collecting before the pipeline)
- [x] T043 [P] [US3] Other READMEs (R10): `sdk/stanford/Forestry.StanForD.Harvesting/README.md`, `sdk/parquet/Forestry.Parquet/README.md` and `sdk/biometria/README.md` replace "directive" with "pipeline policy" and name deserialization policies as such where both could be meant (2026-11-30: Harvesting's "Pipeline directives" section is "In the client, per chunk or input"; Parquet's "Writing is a pipeline directive" is "Writing happens before the pipeline"; Biometria's policies named as deserialization policies; no "directive" left except Core's line on its earlier pipeline)
- [x] T044 [US3] Run `dotnet test Forestry.Core.slnx` (T036-T037 pass with the README) and `dotnet pack src/Forestry.Core.csproj -c Release -p:Release=true` fails only on the CHANGELOG's missing release date (FSDK00003), as expected before a release (2026-11-30: 44 tests pass, 0 warnings; the release pack fails only on FSDK00003, and a preview pack gives `Forestry.Core.1.0.0-beta.2.nupkg` with the README, XML docs and one dependency, System.ClientModel 1.17.0)

**Checkpoint**: Forestry.Core explains itself and can be released to the preview feed.

---

## Phase 4: Polish & Cross-Cutting Concerns

- [x] T045 Validate `quickstart.md` end to end (scenarios 1-4 locally; scenario 5, the release dry run, on GitHub after the pull request merges); tick `checklists/requirements.md`; spec status Implemented in `spec.md`; sync the story issues and #171 with this file (2026-11-30: quickstart 1-4 pass: 44 tests in about 2 seconds, `-warnaserror` build clean, `src` down to 292 lines (+296/-2,042 against `main`), the README check passing; scenario 5, the release dry run, runs on GitHub after the merge; requirements checklist all ticked; spec Implemented; #171-#174 synced)
- [x] T046 Pull request to `main` (the developer merges); then the release to the preview feed and #141's revisit can start (2026-11-30: #175)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 0**: T002 before the review gates (they run on the story issues); T003-T007 before any shell.
- **US1 (Phase 1)**: first; T004 before T025 (the project references System.ClientModel before the old
  code goes).
- **US2 (Phase 2)**: after US1 (T028 needs `ForestryClientPipeline`; `RecordingRetryPolicy` needs
  `ForestryRetryPolicy`).
- **US3 (Phase 3)**: after US1 and US2 (it documents them).
- **Polish**: after US3.

### Within Each Story

Shells → review gate → implementation → test run. In US1: T023 before T024 (the factory sets the
retry policy), and T025 last (the old tests go with the old code).

### Parallel Opportunities

- Phase 0: T003, T005, T006, T007 in parallel; T004 after T003.
- Shells in each story are all [P] (independent tests, by file).
- In US3: T040-T043 in parallel beside T039.

## Parallel Example: User Story 3

```text
T039 README.md
T040 CHANGELOG.md
T041 Directory.Build.props, .github/workflows/ci.yml, .github/workflows/release.yml
T042 README.md (repository root)
T043 the StanForD Harvesting, Parquet and Biometria READMEs
```

## Implementation Strategy

### MVP First (User Story 1 Only)

US1 alone removes the old pipeline and gives the ADX client a System.ClientModel pipeline with a retry
that waits and a `User-Agent`.

### Incremental Delivery

US1 → US2 (policies and `ActionPipelinePolicy`) → US3 (README, other READMEs, shipping) → polish and
PR. Each story ends green, with its gate closed by the developer.

## Notes

- `tasks.md` is the truth (G0); #171 and the story issues mirror it.
- Design changes found while implementing go back to research.md and the spec first (C5, G0).
- If System.ClientModel fixes #64378 before this merges, T008 fails: drop the workaround's retry
  default (keep `ForestryRetryPolicy` for jitter, the maximum delay and the `TimeProvider`) and amend R3.
