# Forestry Core

Forestry's clients send their data to big data resources (first Azure Data Explorer, through Azure Blob
Storage) over HTTP, through a **client pipeline**: an ordered chain of pipeline policies ending in a
transport, with retries in between. That pipeline is
[System.ClientModel](https://www.nuget.org/packages/System.ClientModel)'s, used as it is. Forestry.Core
adds three pieces on top of it that Forestry's clients share and System.ClientModel lacks: a pipeline
with Forestry's defaults, a retry policy with jitter and a maximum delay, and a pipeline policy made
from a delegate.

Free under the MIT license. Depends only on System.ClientModel.

## Why System.ClientModel

System.ClientModel is Microsoft's vendor-neutral infrastructure for .NET clients of web services:
MIT-licensed and maintained by Microsoft. The [OpenAI .NET SDK](https://github.com/openai/openai-dotnet)
builds on it, and so does Azure.Core, under every Azure SDK for .NET. Anyone who has used either knows
this pipeline already: `ClientPipeline`, `PipelinePolicy`, `PipelineTransport`, `RequestOptions`.

Forestry's code is to be ported to Java, Python and other languages. Microsoft has the same
vendor-neutral cores there, both in beta: [`io.clientcore:core`](https://mvnrepository.com/artifact/io.clientcore)
for Java and [`corehttp`](https://github.com/Azure/azure-sdk-for-python/tree/main/sdk/core/corehttp) for
Python. A port of Forestry sits on those, with the same pieces on top.

Forestry.Core used to hold a pipeline of its own (as Forestry.Turn), in the words of conversation
analysis: intentions, answers and directives. It was replaced by System.ClientModel's in 1.0.0-beta.2;
the [CHANGELOG](CHANGELOG.md) lists each type removed and what replaces it.

## Quick start

```csharp
ClientPipelineOptions options = new();
ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);

using PipelineMessage message = pipeline.CreateMessage(new Uri("https://example.test/container/blob"), "PUT");
message.Request.Content = BinaryContent.Create(BinaryData.FromString("telemetries"));

await pipeline.SendAsync(message);
int status = message.Response!.Status;   // 201
```

`MyClient` stands for the Forestry client creating the pipeline, for example the ADX client: its
assembly's name and version go into the `User-Agent`. The options are the client user's, and Forestry
never changes them.

## What Forestry adds

| Piece | What System.ClientModel lacks | Java (`io.clientcore:core`) | Python (`corehttp`) |
|---|---|---|---|
| `ForestryClientPipeline` | Its default retry policy does not wait ([#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378)); Forestry sets `ForestryRetryPolicy` when the options set none, and adds System.ClientModel's `UserAgentPolicy` with the client's assembly. | A helper over `HttpPipelineBuilder` adding the retry and user-agent policies | A helper building a `PipelineClient` with `UserAgentPolicy` and `RetryPolicy` |
| `ForestryRetryPolicy` | Its retry has no jitter, no maximum delay, and waits on the real clock. | `HttpRetryPolicy` with retry options | `RetryPolicy` (backoff factor, maximum backoff) |
| `ForestryBearerTokenPolicy` | Its `BearerTokenPolicy` asks for a token on every request and keeps none (#222); Forestry's reuses the token until shortly before it expires. | `BearerTokenAuthenticationPolicy`, which caches | `BearerTokenCredentialPolicy`, which caches |
| `ActionPipelinePolicy` | A policy is always a class; the OpenAI .NET SDK writes its own `GenericActionPipelinePolicy`. | A lambda implementing `HttpPipelinePolicy` | A `SansIOHTTPPolicy` with `on_request` |

## Pipeline policies

A pipeline policy is one step of the pipeline: it acts on the message, then passes it to the next
step. Forestry.Serialization has *deserialization policies* too, rules applied to every value read
from a document; they are a different thing, so this README always says which.

### At each position

A policy runs at one of three positions: once per call, on every try, or right before the request
leaves on every try. The retry policy sits between per call and per try.

```csharp
options.AddPolicy(
    new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-version", "2025-01-05")),
    PipelinePosition.PerCall);          // once per call
options.AddPolicy(
    new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-date", DateTimeOffset.UtcNow.ToString("r"))),
    PipelinePosition.PerTry);           // on every try, so each retry has a fresh date
options.AddPolicy(
    new ActionPipelinePolicy(message => message.Request.Headers.Set("x-ms-client-request-id", Guid.NewGuid().ToString())),
    PipelinePosition.BeforeTransport);  // right before the request leaves, on every try

ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
```

On a call that fails once and succeeds on its retry:

| Position | Runs |
|---|---|
| `PerCall` | 1 |
| `PerTry` | 2 |
| `BeforeTransport` | 2 |

Policies at the same position run in the order added. A client's own policies, passed to
`ForestryClientPipeline.Create`, run before the user's at the same position; per call, after the
`User-Agent` is set.

### For one call

`RequestOptions` adds policies to one call without changing the pipeline:

```csharp
RequestOptions oneCall = new();
oneCall.AddPolicy(
    new ActionPipelinePolicy(blob => blob.Request.Headers.Set("x-ms-blob-type", "BlockBlob")),
    PipelinePosition.PerCall);

message.Apply(oneCall);
await pipeline.SendAsync(message);
```

### From a delegate

For a header or a query parameter, `ActionPipelinePolicy` saves writing a class:

```csharp
ActionPipelinePolicy contractHeader = new(message =>
    message.Request.Headers.Set("x-ms-meta-contract", contract));

options.AddPolicy(contractHeader, PipelinePosition.PerCall);
```

The action runs the same way on synchronous and asynchronous sends; if it throws, the call ends with
that exception. A policy that must stop the pipeline, or do asynchronous work, is a class deriving
from `PipelinePolicy`.

## Retries

### Forestry's retry policy

```csharp
ClientPipelineOptions options = new()
{
    RetryPolicy = new ForestryRetryPolicy(maxRetries: 5, maxDelay: TimeSpan.FromSeconds(10))
};
```

`ForestryRetryPolicy` is System.ClientModel's `ClientRetryPolicy` with three additions:

- **Delays**: System.ClientModel's 0.8 seconds doubled per retry (0.8, 1.6, 3.2 seconds for the
  default 3 retries), varied by a random factor between 0.8 and 1.2 so that many clients failing
  together do not retry together, and never above the maximum delay (1 minute by default).
- **`Retry-After`**: waited when the resource asks for longer than the computed delay. When it asks
  for longer than the maximum delay, the call is not retried and ends with that response: retrying
  earlier than the resource asked would fail again. A date in the past, or a value that cannot be
  read, is ignored.
- **A clock**: waits go through a `TimeProvider`, so tests replace it and never wait.

What is retried is System.ClientModel's choice: 408, 429, 500, 502, 503, 504 and network failures, up
to the maximum retries. Cancelling the call ends the wait and the call.

### Retries stack

System.ClientModel's transport sends through an `HttpClient`, and a client may pass its own. An
`HttpClient` can carry handlers, and a common one retries: in ASP.NET apps, `IHttpClientFactory` with
`AddStandardResilienceHandler()` or a Polly policy gives every `HttpClient` its own retries. The
pipeline cannot see inside the `HttpClient`: to its retry policy, one call to the transport is one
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

Say Blob Storage answers 503 for a while. The pipeline's first try calls the `HttpClient`, whose
handler sends, gets 503, waits and retries up to 3 times, then returns the last 503. The pipeline sees
one failed try, waits, and tries again, and the handler again makes up to 4 attempts. One call makes up
to **4 × 4 = 16 requests** instead of 4. That matters:

- **Load**: retries are meant to give a struggling resource room; 16 requests per call from every node
  can keep a throttled storage account throttled.
- **Time**: the handler's waits run inside each of the pipeline's tries, so a call takes far longer to
  fail than either layer's settings suggest.
- **Timeouts**: the pipeline's network timeout applies per try, while the handler spends that time on
  its own retries.
- **Big bodies**: an upload of a whole collection may be sent up to 16 times.
- **Hidden attempts**: the pipeline's logs say 4 tries while the resource saw 16.

So one layer owns retries. Either the pipeline does (Forestry's default: pass an `HttpClient` without
a retry handler), or the `HttpClient` does, and the pipeline does not retry:

```csharp
ClientPipelineOptions options = new()
{
    Transport = new HttpClientPipelineTransport(retryingClient),
    RetryPolicy = new ClientRetryPolicy(maxRetries: 0)   // the HttpClient owns retries
};
ClientPipeline pipeline = ForestryClientPipeline.Create(options, typeof(MyClient).Assembly);
```

Forestry keeps a retry policy the options set, so the zero stays. Nothing detects stacked retries in
code: an `HttpClient`'s handlers are not visible from outside.

## System.ClientModel's gaps

Known gaps in System.ClientModel 1.17.0 that affect Forestry's clients, and what Forestry does about
them. A workaround is removed once a fixed System.ClientModel is referenced.

| Gap | Upstream | Forestry |
|---|---|---|
| `ClientRetryPolicy.Default` retries without waiting: it is built before its default delay is set | [Azure/azure-sdk-for-net#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378) | Worked around: `ForestryClientPipeline` sets `ForestryRetryPolicy` when the options set no retry policy. `SystemClientModelGapTests` shows the gap and fails once it is fixed, saying to remove the workaround. |
| No jitter and no maximum delay; `Retry-After` waited however long | | `ForestryRetryPolicy` |
| `retry-after-ms` and `x-ms-retry-after-ms` not honoured, only `Retry-After` | [Azure/azure-sdk-for-net#64378](https://github.com/Azure/azure-sdk-for-net/issues/64378) | Listed only |
| Every 429 is retried, even an answer waiting cannot fix (e.g. a quota used up) | | Listed only: a client decides through its own classifier or retry policy |
| Retries stack with an `HttpClient`'s own retry handler | | Listed only (above) |
| `BearerTokenPolicy` asks its provider for a token on every request and keeps none; with the Azure CLI's credential that is about a second a request | Not filed: possibly by design, leaving caching to the provider (Azure.Core's policy caches) | Worked around: `ForestryBearerTokenPolicy`, used by Forestry's clients. `SystemClientModelGapTests` shows the gap and fails once it is fixed, saying to remove the workaround (#222). |

## Tests

```powershell
dotnet test sdk/core/Forestry.Core/Forestry.Core.slnx
```

No test uses the network: requests go to a scripted handler behind System.ClientModel's own
`HttpClientPipelineTransport`, and retries wait on a fake clock. Every example in this README is a test
in `ReadmeTests`, which also checks that the README shows each one as tested.
