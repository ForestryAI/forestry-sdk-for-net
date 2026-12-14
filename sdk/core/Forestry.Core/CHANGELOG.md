# Release History

## 1.0.0-rc.2 (2026-12-14)

### Features Added
- `ForestryBearerTokenPolicy` authenticates requests with a bearer token and reuses it until its refresh time, or 5
  minutes before it expires; one request at a time asks for a token, a `401` drops it, and a token that cannot be
  renewed is used until it expires (#222). System.ClientModel's `BearerTokenPolicy` asks for a token on every request:
  with the Azure CLI's credential, about a second each.

## 1.0.0-rc.1 (2026-12-01)

The first release of Forestry.Core, and its first on nuget.org: the unreleased 1.0.0-beta.2 renamed as a release candidate, with nothing else changed (#175).

## 1.0.0-beta.2 (Unreleased)

Forestry's clients now use [System.ClientModel](https://www.nuget.org/packages/System.ClientModel)'s
client pipeline as it is, and Forestry.Core holds only the pieces Forestry adds on top of it (Core spec
001, #171). The earlier pipeline of Forestry's own is removed; no release shipped it.

### Breaking Changes
- The pipeline is System.ClientModel's (#172). Each removed type, and what replaces it:

  | Removed | System.ClientModel's replacement |
  |---|---|
  | `Pipe` | `ClientPipeline`, created through `ForestryClientPipeline.Create` |
  | `ClientOptions` | `ClientPipelineOptions` |
  | `AdjacencyPair`, `AdjacencyPairContext` | `PipelineMessage` |
  | `Intention`, `IntentionContent`, `IntentionType`, `IntentionDimensions` | `PipelineRequest`, `BinaryContent`, `PipelineRequestHeaders` |
  | `Answer`, `Answer<T>`, `NullableAnswer<T>`, `AnswerDimensions` | `PipelineResponse`, `ClientResult<T>`, `PipelineResponseHeaders` |
  | `Turning`, `TurningDirective` | `PipelineTransport` (`HttpClientPipelineTransport`) |
  | `Directive`, `PipelineDirectivePosition` | `PipelinePolicy`, `PipelinePosition` |
  | `RetryDirective`, `RetryOptions`, `Delaying` | `ClientRetryPolicy`, or `ForestryRetryPolicy` |
  | `AnswerAnalyzer` | `PipelineMessageClassifier` |
  | `Dimension` | request and response headers |
  | `ConversationContext` | none (it was an empty placeholder) |
  | `StreamExtensions.ToBinaryData` | `BinaryData.FromStream` |

- References System.ClientModel 1.17.0 instead of System.Memory.Data, which comes with it.

### Features Added
- `ForestryClientPipeline.Create`: System.ClientModel's pipeline with Forestry's defaults. The client
  user's options are copied, never changed; when they set no retry policy, the copy gets
  `ForestryRetryPolicy`, working around System.ClientModel's default retry policy, which retries
  without waiting ([Azure/azure-sdk-for-net#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378));
  System.ClientModel's `UserAgentPolicy` names the client's assembly and version (#172).
- `ForestryRetryPolicy`: System.ClientModel's `ClientRetryPolicy` with jitter (×0.8 to 1.2), a maximum
  delay (1 minute by default), a `Retry-After` above the maximum ending the call instead of retrying,
  and waits through a `TimeProvider` (#172).
- `ActionPipelinePolicy`: a pipeline policy from an `Action<PipelineMessage>` (#173).
- README: why System.ClientModel, pipeline policies at each position and for one call, retries and
  how they stack with an `HttpClient`'s own, System.ClientModel's gaps; every example a test (#174).

## 1.0.0-beta.1

### Breaking Changes
- Renamed the package and namespace `Forestry.Turn` to `Forestry.Core`, moved from `sdk/turn` to
  `sdk/core`: it is becoming the core for clients, not only the pipeline. Type names are unchanged.
- Renamed `Question`/`QuestionType`/`QuestionContent`/`QuestionDimensions` to
  `Intention`/`IntentionType`/`IntentionContent`/`IntentionDimensions`, and
  `PipelineDirectivePosition.EachQuestion` to `EachIntention`.
- Renamed `Transition`/`TransitionDirective` to `Turning`/`TurningDirective`,
  `ClientOptions.Transition` to `ClientOptions.Turning`,
  `PipelineDirectivePosition.BeforeTransition` to `BeforeTurning`, and `Pipe.TransitionAsync` to
  `Pipe.TurnAsync` — the project is Turn, and an intention is turned into an answer, not
  transitioned.

### Other Changes
- Added `PipeTests` covering the end-to-end pipeline shape: a successful turning, retry until
  success, retry exhaustion, and directive position ordering (`EachIntention` once,
  `BeforeTurning` once per attempt). Two pending tests document known gaps: `Pipe` has no
  synchronous entry point, and `ConversationContext` isn't wired into `CreateAdjacencyPair` yet.
- Fixed `TestingTurning` (test helper, formerly `TestingTransition`) never invoking its turning
  delegate or setting `AdjacencyPair.Answer`, which made it unusable for anything beyond
  construction.
