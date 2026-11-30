# Data Model: Forestry.Core on System.ClientModel

Forestry.Core holds no data. Its "entities" are three types on top of System.ClientModel, each with the
gap it fills (C0) and its counterpart in Java and Python (C1). Counterparts name Microsoft's
vendor-neutral cores, both in beta: Java `io.clientcore:core`, Python `corehttp`; names are checked
against them when a port starts.

## ForestryClientPipeline (static)

- **Fills**: System.ClientModel's default retry policy does not wait (#64378); every Forestry client
  should send the same `User-Agent` form.
- **Builds on**: `ClientPipeline.Create(options, perCall, perTry, beforeTransport)`,
  `ClientPipelineOptions.Clone()`, `UserAgentPolicy`.
- **Inputs**: the client user's `ClientPipelineOptions` (never changed); the client's assembly; an
  optional application id (at most 24 characters, System.ClientModel's limit); the client's own
  policies per position (optional).
- **Rules**:
  - The options are cloned; the clone gets `ForestryRetryPolicy` when its `RetryPolicy` is null.
  - `UserAgentPolicy(clientAssembly, applicationId)` is the first per-call client policy, before the
    client's own per-call policies.
  - The result is System.ClientModel's `ClientPipeline`; the clone is frozen by it.
- **Counterparts**: Java: a helper over `HttpPipelineBuilder` adding the retry and user-agent policies;
  Python: a helper building a `PipelineClient` with `policies=[UserAgentPolicy, RetryPolicy, ...]`.

## ForestryRetryPolicy : ClientRetryPolicy

- **Fills**: System.ClientModel's retry has no jitter, no maximum delay, and waits on the real clock.
- **Builds on**: `ClientRetryPolicy` (`GetNextDelay`, `ShouldRetry`, `Wait`, `WaitAsync`, all
  `protected virtual`).
- **Fields**: `MaxRetries` (default 3), `MaxDelay` (default 1 minute), `TimeProvider` (default
  `TimeProvider.System`).
- **Rules**:
  - Delay before retry *n*: `0.8 s × 2^(n-1)` (System.ClientModel's), × a random factor in [0.8, 1.2)
    when the response has no `Retry-After`; never above `MaxDelay`.
  - `Retry-After` (seconds or HTTP date): waited when longer than the computed delay and not above
    `MaxDelay`; above `MaxDelay` the call is **not retried** and ends with that response; in the past,
    or unreadable, it is ignored.
  - Retriable as System.ClientModel's classifier says (408, 429, 500, 502, 503, 504, network failures),
    up to `MaxRetries`.
  - Waiting through `TimeProvider`; cancellation ends the wait and the call.
- **Validation**: `MaxRetries` ≥ 0; `MaxDelay` > 0; otherwise `ArgumentOutOfRangeException`.
- **Counterparts**: Java: `HttpRetryPolicy` with retry options (jitter and cap built in); Python:
  `RetryPolicy` (backoff factor, maximum backoff).

## ActionPipelinePolicy : PipelinePolicy

- **Fills**: System.ClientModel has no policy from a delegate (the OpenAI .NET SDK writes its own).
- **Builds on**: `PipelinePolicy.ProcessNext`/`ProcessNextAsync`.
- **Fields**: the `Action<PipelineMessage>` (required, not null).
- **Rules**: runs the action on the message, then passes it on, in `Process` and `ProcessAsync`
  alike; an exception from the action ends the call with that exception, unchanged; the action cannot
  stop the pipeline.
- **Counterparts**: Java: a lambda implementing `HttpPipelinePolicy`; Python: a `SansIOHTTPPolicy`
  with `on_request`.

## Removed (FR-001)

| Removed | System.ClientModel's replacement |
|---|---|
| `Pipe` | `ClientPipeline` (through `ForestryClientPipeline.Create`) |
| `ClientOptions` | `ClientPipelineOptions` |
| `AdjacencyPair`, `AdjacencyPairContext` | `PipelineMessage` |
| `Intention`, `IntentionContent`, `IntentionType`, `IntentionDimensions` | `PipelineRequest`, `BinaryContent`, `PipelineRequestHeaders` |
| `Answer`, `Answer<T>`, `NullableAnswer<T>`, `AnswerDimensions` | `PipelineResponse`, `ClientResult<T>`, `PipelineResponseHeaders` |
| `Turning`, `TurningDirective` | `PipelineTransport` (`HttpClientPipelineTransport`) |
| `Directive`, `PipelineDirectivePosition` | `PipelinePolicy`, `PipelinePosition` |
| `RetryDirective`, `RetryOptions`, `Delaying` | `ClientRetryPolicy` (`ForestryRetryPolicy`) |
| `AnswerAnalyzer` | `PipelineMessageClassifier` |
| `Dimension` | request and response headers |
| `ConversationContext` | none (an empty placeholder) |
| `StreamExtensions.ToBinaryData` | `BinaryData.FromStream` |
