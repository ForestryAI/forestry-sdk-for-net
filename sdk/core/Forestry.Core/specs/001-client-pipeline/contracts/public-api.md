# Contract: Forestry.Core's public API after spec 001

Namespace `Forestry.Core`. Everything else a client uses is System.ClientModel's
(`System.ClientModel`, `System.ClientModel.Primitives`). Shapes, not code; XML docs on every member.

```csharp
public static class ForestryClientPipeline
{
    // Clones options; sets ForestryRetryPolicy when options.RetryPolicy is null;
    // adds UserAgentPolicy(clientAssembly, applicationId) first per call.
    public static ClientPipeline Create(
        ClientPipelineOptions options,
        Assembly clientAssembly,
        string? applicationId = null);

    public static ClientPipeline Create(
        ClientPipelineOptions options,
        Assembly clientAssembly,
        string? applicationId,
        ReadOnlySpan<PipelinePolicy> perCallPolicies,
        ReadOnlySpan<PipelinePolicy> perTryPolicies,
        ReadOnlySpan<PipelinePolicy> beforeTransportPolicies);
}

public class ForestryRetryPolicy : ClientRetryPolicy
{
    public ForestryRetryPolicy(
        int maxRetries = 3,
        TimeSpan? maxDelay = null,          // 1 minute
        TimeProvider? timeProvider = null); // TimeProvider.System

    public TimeSpan MaxDelay { get; }
    public TimeProvider TimeProvider { get; }

    protected override bool ShouldRetry(PipelineMessage message, Exception? exception);
    protected override TimeSpan GetNextDelay(PipelineMessage message, int tryCount);
    protected override void Wait(TimeSpan time, CancellationToken cancellationToken);
    protected override Task WaitAsync(TimeSpan time, CancellationToken cancellationToken);
}

public sealed class ActionPipelinePolicy : PipelinePolicy
{
    public ActionPipelinePolicy(Action<PipelineMessage> action);

    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex);
    public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex);
}
```

## Behaviour the tests hold to

| Behaviour | Story | Test class |
|---|---|---|
| `ClientRetryPolicy.Default` retries 4 times in under 500 ms (the gap; fails once fixed upstream) | US1, C2 | `SystemClientModelGapTests` |
| No retry policy set → retries spaced at least the base delay × 0.8, growing | US1 | `ForestryClientPipelineTests` |
| A retry policy the client set is kept | US1 | `ForestryClientPipelineTests` |
| The client's options are not changed, and frozen options can be used again | US1 | `ForestryClientPipelineTests` |
| `User-Agent` names the client's assembly and version, the application id first | US1 | `ForestryClientPipelineTests` |
| Delays grow, vary within [0.8, 1.2), never exceed `MaxDelay` | US1, C3 | `ForestryRetryPolicyTests` |
| `Retry-After` within `MaxDelay` waited; above it, no retry; past or unreadable, ignored | US1, C3 | `ForestryRetryPolicyTests` |
| Cancellation during a wait ends the call, no further try | US1, C3 | `ForestryRetryPolicyTests` |
| 400/404 tried once; 503 twice then 201 ends 201 after 3 tries | US1 | `ForestryRetryPolicyTests` |
| Per call once, per try and before transport on every try, in the order added | US2 | `PipelinePolicyTests` |
| A policy for one call through `RequestOptions` runs only for that call | US2 | `PipelinePolicyTests` |
| `ActionPipelinePolicy` sets a header, sync and async; its exception ends the call unchanged | US2 | `PipelinePolicyTests` |
| No credential header or SAS `sig` value in any exception Forestry's types raise | US2, S0 | `PipelinePolicyTests` |
| Every README example runs | US2, US3 | `ReadmeTests` |
| No old type remains in the public API | US1 | `ForestryClientPipelineTests` (reflection over the assembly) |
