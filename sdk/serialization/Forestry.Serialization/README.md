# Forestry Serialization

Forestry Serialization is where the Forestry SDK turns telemetries from forestry devices into big
data (see [Telemetry, monitoring and observability](../../../README.md#telemetry-monitoring-and-observability)). What a device writes, such as a StanForD Harvesting document from a harvester, is deep and
nested; what a big data resource reads is flat. This package turns one into the other: it reads a
document forward, once, and hands out **telemetries**. A telemetry is an abstraction with no nested structures,
made before a big data format is chosen and before any pre-washing or customization of the data.
What matters is that each telemetry is self-contained, so whatever processing comes next needs nothing
else to make sense of it.

A client takes in the whole incoming document and hands it to deserialization, whose telemetries feed the
client's pipeline on the way from device output to big data input: no telemetry reaches the pipeline
without it. Telemetries come out one at a time, so the pipeline is free to gather them into collections for the
outgoing format rather than turning one document into one output.
The SDK's [README](../../../README.md#big-data-clients) shows how the pieces fit together.

Telemetries go forward from the incoming document to what comes next: one instance of your own class per
occurrence in the document, handed out as soon as it is complete. Nothing keeps a telemetry once it is
handed out unless a policy asks to, so a document of a million telemetries costs about the same memory as
one of a thousand. StanForD from harvesting and forwarding machines was the driving force and is the
real data this is developed and tested against, but the concept is operative metrics from forestry
devices: neither this package nor `Forestry.Serialization.Xml` is limited to StanForD.

The design is specified with spec-kit: the rules are in the
[constitution](.specify/memory/constitution.md), the slices are
[spec 001, walking skeleton](specs/001-walking-skeleton/spec.md),
[spec 002, deserialization context](specs/002-reading-context/spec.md),
[spec 003, big data orientation](specs/003-big-data-orientation/spec.md) and
[spec 004, writing telemetries](specs/004-writing-telemetries/spec.md), each with its decisions in
its research.md. Some of the design is adapted from
Microsoft's open-source .NET runtime; see [THIRD-PARTY-NOTICES.md](../../../THIRD-PARTY-NOTICES.md).

## Try the preview

Preview packages are attached to this repository's
[GitHub releases](https://github.com/ForestryAI/forestry-sdk-for-net/releases), with no sign-in needed.
Download `Forestry.Serialization.<version>.nupkg` from the latest `Forestry.Serialization/v…` release into a folder, then:

```bash
dotnet nuget add source <folder> -n forestry-preview
dotnet add package Forestry.Serialization --prerelease
```

## Packages

- **Forestry.Serialization**: the format-agnostic core: telemetries, options, type definitions, converters,
  the pipelines that build telemetries, and writing them through a telemetry writer and bounded
  writers. It knows no format.
- **Forestry.Serialization.Xml**: the XML format. Its options (`DeserializeXmlOptions`) choose XML and
  its reader feeds the core.

## Flattening a document into telemetries

A telemetry class extends `Telemetry`. Its public properties and fields are set from the document by name:

```csharp
public sealed class Log : Telemetry
{
    public int LogKey { get; set; }

    public decimal LogVolume { get; set; }
}
```

A telemetry is the unit deserialization hands out, and it is flat: every member is a single value, a
primitive, a `string`, an enum, or a struct that formats to UTF-8 and parses from text (e.g. `Guid`,
`DateTimeOffset`), or a nullable of one of these. Never a nested object, a collection or a composite
struct, so each member can become one column in any big data format, JSON Lines or Parquet alike.
"Telemetry" names that unit, as the SDK's [README](../../../README.md#telemetry-monitoring-and-observability)
defines it; a format's own units keep their names (e.g. a Parquet row group).

Add the telemetry types to the format's options, then deserialize. Every `<Log>` element becomes one `Log`
telemetry, in document order; elements and members that match nothing are ignored.

```csharp
DeserializeXmlOptions options = new();
options.Telemetries.Add<Log>();

foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(xml, options))
{
    Log log = (Log)telemetry;
    // use log.LogKey and log.LogVolume, then let it go
}
```

`Deserialize` takes a `string` or UTF-8 bytes (`ReadOnlyMemory<byte>`, so a `byte[]` too) and
returns a lazy `IEnumerable<Telemetry>` that can be enumerated once. Telemetries are classes, so a plain cast
gives the typed telemetry.

### Checking and casting telemetries

`Telemetry.Is<T>()` checks a telemetry's class and `Telemetry.AsType<T>()` gives the typed telemetry. They matter most when
several telemetry types come from one pass:

```csharp
foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(xml, options))
{
    if (telemetry.Is<Log>())
    {
        Log log = telemetry.AsType<Log>();
        // use log.LogKey and log.LogVolume
    }
}
```

- `Is<T>()` works as C#'s `is`: it is true for `T` and for classes deriving from it.
- `AsType<T>()` returns the same instance, with its values already typed: nothing is copied or
  converted. When the telemetry is not a `T`, it throws an `InvalidCastException` naming both classes
  by their full names (e.g. `A telemetry of type 'MyApp.Stem' is not a 'MyApp.Log'.`).
- A plain cast, or C#'s own `is` and `as`, works too; `AsType<T>()` only adds the clearer message.

### Reading a stream or pipe asynchronously

A large document does not need to be in memory: `DeserializeAsync` reads a `Stream` or a
`PipeReader` and returns a lazy `IAsyncEnumerable<Telemetry>`, enumerable once, with the same telemetries as
`Deserialize`:

```csharp
await using FileStream file = File.OpenRead("harvest.hpr");

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(file, options, cancellationToken))
{
    Log log = (Log)telemetry;
}
```

- Each telemetry is handed out as soon as its end is read, without waiting for more input.
- The bytes can be split anywhere, even inside a name or a value: the telemetries are the same.
- A stream is left open; a `PipeReader` is the caller's to complete.
- The options are checked and locked at the call, as with `Deserialize`. The cancellation token,
  and one passed to `WithCancellation`, cancel a move that waits for bytes.

### Names, constructors and converters

- **Names**: by default a telemetry matches an element named like its class and a member an element named
  like the member. The XML package's `[XmlElementName("Tree")]` on the class, or
  `[XmlElementName("Volume")]` on a property or field, uses the document's name instead: names in the
  document belong to the format, not to this package.
- **Constructor**: deserialization uses the constructor marked `[TelemetryConstructor]`, whatever its
  accessibility. Without a mark it uses the class's only public constructor, which for a class that
  declares none is the one C# provides; with several public constructors and no mark, it cannot
  choose. In this slice the constructor takes no parameters: members are set from the document or
  by policies.
- **Converters**: each member's text is converted to its type once, invariant culture: text,
  booleans, integers, decimals, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`,
  `Guid`, enums (by name, ignoring case) and the other types parsable from UTF-8, plus their
  `Nullable<T>`. A format adds its own defaults (XML reads `1` and `0` as
  booleans). Your own `Converter<T>` added to `options.Converters` wins over both.
- **Empty elements**: `<LogVolume />` sets `null` where the member allows it, otherwise the type's
  default.

### Changing behavior with policies

Policies change what happens while telemetries are built, without touching the format. Two kinds, in
`Forestry.Serialization.Policies`:

- **Enumeration policies** (`EnumerationPolicy`) act per telemetry: when it is constructed (`Construct`),
  when each member is set (`Set`), when it completes (`Complete`), and when the enumeration ends
  (`Clear`). Each method gets the enumeration's deserialization context (see below) and the next step
  as `next`: call it to keep the default. Override only what you need; a policy takes part in exactly
  the methods it overrides.
- **Definition policies** (`DefinitionPolicy`) act once, when the options lock, and decide which
  public properties and fields of a telemetry type are members (`IncludeMember`).

```csharp
public sealed class AuditingPolicy : EnumerationPolicy
{
    public override void Set<T>(ContextTelemetry telemetry, PropertyDefinition<T> property, T value,
        DeserializeContext context, Action<ContextTelemetry, T> next)
    {
        // inspect or change the value, then let the setter run
        next(telemetry, value);
    }
}

DeserializeXmlOptions options = new();
options.Telemetries.Add<Log>();
options.Policies.Add<Log>(new AuditingPolicy());                 // every member of Log
options.Policies.Add<Log>(nameof(Log.LogKey), new AuditingPolicy()); // only LogKey
```

- **Attaching**: `[Policy<TPolicy>]` on a telemetry class or member, or through `options.Policies`: for
  every telemetry type (`Add(policy)`), one type (`Add<TTelemetry>(policy)`) or one member
  (`Add<TTelemetry>(memberName, policy)`, `Set` only). The options win over attributes; the most specific
  target wins, and policies added through the options for the same target run in the order added.
- **Lifetime**: a policy lives as long as its options; keep what one enumeration needs in its
  deserialization context, not in the policy's fields. `Clear(context)` runs once when each
  enumeration ends. Options with enumeration policies serve one enumeration at a time: use one
  options instance per concurrent deserialization.
- Policies are configuration: once the options are used, adding one throws.

### Telemetries that need each other: the deserialization context

Some telemetries carry what other telemetries need: a site whose key every order should carry, a contact whose
name belongs on its site. Each enumeration has a **deserialization context**
(`DeserializeContext`, in `Forestry.Serialization.Reading`) that its enumeration policies share.
Every telemetry is in it from its start to its end (open), so a policy sees the telemetries around the one it is
building. When a telemetry completes, its policies decide two things, each at most once:

- **whether it comes out**: `telemetry.Enumerate(false)` keeps it out of the enumeration;
- **how long it stays**: `telemetry.Keep(Lifetime.UntilEnd)` or `telemetry.Keep(Lifetime.UntilReleased)`, until
  a later policy calls `context.Release(telemetry)`.

What no policy decides gets the default: a telemetry comes out when its type was added to the options, and
leaves the context at its end. Here every order carries its site's key, and no site comes out:

```csharp
public sealed class SiteKeptOut : EnumerationPolicy
{
    public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
    {
        telemetry.Enumerate(false);         // no Site telemetries in the enumeration
        telemetry.Keep(Lifetime.UntilEnd);  // telemetries after the site can still find it
        next(telemetry);
    }
}

public sealed class OrderWithSiteKey : EnumerationPolicy
{
    public override void Complete(ContextTelemetry telemetry, DeserializeContext context, Action<ContextTelemetry> next)
    {
        Site site = context.Telemetries<Site>().Single().Telemetry.AsType<Site>();
        telemetry.Set(nameof(Order.SiteKey), site.SiteKey);
        next(telemetry);
    }
}

DeserializeXmlOptions options = new();
options.Telemetries.Add<Site>().Add<Order>();
options.Policies.Add<Site>(new SiteKeptOut()).Add<Order>(new OrderWithSiteKey());
```

- **Finding telemetries**: `context.Telemetries<TTelemetry>()` gives the open and kept telemetries of a type, oldest first, as
  a snapshot (releasing telemetries while you loop over it takes effect for the next query). Telemetries nest by
  the document's structure, so `context.Parent(telemetry)`, `Ancestors(telemetry)`, `Children(telemetry)` and
  `Siblings(telemetry)` find related telemetries still in the context; a parent that already left is not found.
- **Only what has been read so far**: an open telemetry's members that come later in the document are not
  set yet. `telemetry.IsSet(nameof(Site.SiteKey))` tells, whether the document set it (an empty element
  included) or a policy did through `telemetry.Set(...)`; a plain C# assignment to `telemetry.Telemetry` is not
  tracked.
- **Changing telemetries**: `telemetry.Set(name, value)` works on open telemetries and on kept telemetries that did not come
  out. A telemetry that came out no longer changes: setting one of its members throws. When a telemetry both
  comes out and stays, you get a copy, so nothing you do to it reaches the context, and nothing a
  policy does later reaches yours.
- **Limits and lifetime**: the context keeps at most `options.MaxContextTelemetries` telemetries (default 100;
  open telemetries do not count). Going past it throws a `DeserializeContextLimitException` listing the
  kept telemetries per type. When the enumeration ends, each policy's `Clear(context)` runs once, then
  every telemetry leaves the context.

#### Values inside wrappers, attributes and text (XML)

- **Wrappers**: a member is read only from a direct child of its telemetry's element. For a value one
  level down (`<Stem><SingleTreeProcessedStem><DBH>399</DBH>...`), add the wrapper as a telemetry type
  that does not come out, and let its policy copy the value onto `context.Parent(telemetry)`. A wrapper
  that tells values apart (e.g. `<BoomPositioning boomPositioningCategory="Felling">`) works the
  same way, its policy choosing which member of the parent to set.
- **Attributes and text** come from `Forestry.Serialization.Xml`'s own attributes, since where a value
  comes from is the format's:

  ```csharp
  public sealed class Price : Telemetry
  {
      [XmlAttributeName("currency")]
      public string? Currency { get; set; }   // <Price currency="EUR">

      [XmlElementText]
      public decimal Amount { get; set; }     // <Price ...>0.59</Price>
  }
  ```

  A member marked `[XmlAttributeName]` is set only from that attribute of the telemetry's own element,
  never from a child element of the same name. The text member (or the one named with
  `options.ElementText<TTelemetry>(memberName)`, which wins) takes the last text of the telemetry's own element;
  with no text it is set empty. A member has one source: two of `[XmlElementName]`,
  `[XmlAttributeName]` and `[XmlElementText]` on it fail. Attributes no member asks for are ignored.

### Failing fast

- Before any byte is read, at the `Deserialize` call: no telemetry type added, a member that is not a single
  value (a nested structure, or a struct that formats only to chars), a member whose type no converter
  handles (every failing member of a telemetry type in one message), no constructor that can be chosen, a chosen constructor with parameters,
  two telemetry types or two members read from the same element, and a policy that cannot apply (one on
  a member overriding more than `Set`, or registered for a type or member the options do not have).
- Also before any byte is read (XML): two members reading the same attribute, two text members
  in one telemetry type, or a member with more than one source; `MaxContextTelemetries` changed after the options are used.
- While reading, from a policy: a completion action taken twice or on another telemetry than the one
  completing, a member set on a telemetry that already came out, or more kept telemetries than
  `MaxContextTelemetries` allows.
- While reading: a value that cannot be converted throws a `FormatException` naming the member, its
  path in the document (e.g. `Root/Log/LogKey`) and the class. A document cut off inside a telemetry
  throws, and that telemetry is never handed out.

## Observing a deserialization

A deserialization can be observed: an observer hears each telemetry before the consumer gets it, and then how
the document ended, completed or not. That is what a client needs to build big data collections: it writes
each telemetry into a collection of its own choosing, and seals the collections only when the whole document
has been read. A telemetry cannot say it is the last one; only the deserialization knows when it has ended,
so it tells its observers.

```
DeserializeAsync(document, options)
  ├─ telemetry 1 ─► every observer: OnNextAsync(telemetry 1) ─► the consumer gets telemetry 1
  ├─ telemetry 2 ─► every observer: OnNextAsync(telemetry 2) ─► the consumer gets telemetry 2
  │   …
  └─ the end     ─► every observer: OnCompletedAsync()       ─► MoveNextAsync returns false
                    or, when it did not complete: OnErrorAsync(why)
```

### Adding observers

The deserialize options hold factories of observers, in two lists: `Observers` for synchronous observers
(the BCL's `IObserver<Telemetry>`) and `AsyncObservers` for asynchronous ones
(`Forestry.Serialization.Observing.IAsyncObserver<Telemetry>`). Each factory is called once per
deserialization, when its enumeration starts, so each document gets observers of its own, even when one
options instance reads many documents, one after another or at the same time:

```csharp
DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting();
options.AsyncObservers.Add(() => new CollectingObserver(writeOptions));   // a new observer per document

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(file, options, cancellationToken))
{
    // the observer has already heard this telemetry
}
// the observer heard OnCompletedAsync before the loop ended
```

- A factory returning null skips that deserialization. Factories, like the rest of the options, can be added
  until the options are used, then the lists are read-only.
- Observers are told in list order: asynchronous ones first, then synchronous ones.
- Observers are of `Telemetry`: an observer interested in one telemetry type filters with `is`.
- With no factory, nothing changes: the deserialization is not wrapped and costs nothing more.

### Synchronous and asynchronous

| Deserialization | Observers told | Notes |
|---|---|---|
| `DeserializeAsync` (stream, pipe) | `AsyncObservers` (awaited), then `Observers` (called in place) | the enumeration's cancellation token is passed to `IAsyncObserver` |
| `Deserialize` (string, memory) | `Observers` | refused before anything is read while `AsyncObservers` is not empty: a synchronous deserialization cannot await |

`IAsyncObserver<T>` is the awaitable counterpart of `IObserver<T>`, in the shape of
[Microsoft Orleans](https://learn.microsoft.com/dotnet/orleans/streaming/)' stream observer, without any
reference to Orleans: `OnNextAsync`, `OnCompletedAsync`, `OnErrorAsync`, each taking a `CancellationToken`.

### How a deserialization ends

Every observer hears exactly one end: `OnCompleted` when the document was read completely, otherwise
`OnError` with an exception that says why, and never completion.

| The deserialization | Observers hear | The consumer gets |
|---|---|---|
| read the document completely | `OnCompleted` | the end of the loop |
| failed while reading (e.g. a value that cannot be converted) | `OnError` with that exception | the same exception |
| was cancelled | `OnError` with the `OperationCanceledException` | the same exception |
| was stopped by the consumer before the end (a `break`, the enumerator disposed) | `OnError` with an `EnumerationStoppedException`, which derives from `OperationCanceledException` | nothing: it stopped |
| had an observer throw on a telemetry | `OnError` with that exception, every observer including the one that threw; reading stops | the same exception |
| had a factory throw | `OnError`, the observers already created; nothing is read | the same exception |

- An observer that throws in `OnCompleted` does not keep the others from hearing completion; its exception
  reaches the consumer afterwards (several together in an `AggregateException`).
- Since `EnumerationStoppedException` is an `OperationCanceledException`, code that treats a cancellation
  treats an early stop alike; its type tells the two apart.

### Collections are the client's

Forestry.Serialization defines no collections, groupings, partitions or storage: an observer does that, as
its client needs. A typical observer:

- on each telemetry, finds or opens the collection for it (by telemetry type, by partition, …) and serializes
  the telemetry into it, e.g. a [bounded writer](#bounded-writers) over a file;
- on completion, seals every open collection (completes its writer) and hands it on, e.g. to an upload;
- on an error, abandons every open collection (completes its writer with the error) and deletes it, since a
  part of a document is not a document.

The deserialization waits for each observer call before reading on, so a slow observer slows the reading
rather than filling memory; anything more (buffering, parallel uploads) is the observer's own choice. The
StanForD tests have a complete example, an observer writing one JSON Lines collection per telemetry type over
the masked Harvesting samples:
[CollectingObserver](../../stanford/Forestry.StanForD/test/Fixtures/CollectingObserver.cs).

## Serializing telemetries

Writing is the other direction: telemetries out to a big data format. `DeserializeOptions` read and
`SerializeOptions` write; both share what reading and writing have in common
(`TelemetrySerializationOptions`: telemetry types, converters and the definitions built from them), and
each options instance builds its own. A format package supplies the serialize options:
[Forestry.Serialization.JsonLines](../Forestry.Serialization.JsonLines/README.md) is the first, and the
reference for writing your own. A format can also be a few lines.

### A format: serialize options and a telemetry writer

A format's `SerializeOptions` creates its `TelemetryWriter`, the one class that decides how a telemetry
is framed and how each value is represented. This one writes a telemetry's values joined by `;`, one
telemetry per line:

```csharp
public sealed class LineOptions : SerializeOptions
{
    protected override TelemetryWriter CreateWriter() => new LineWriter();

    private sealed class LineWriter : TelemetryWriter
    {
        private bool _wroteMember;

        public override void WriteStartTelemetry(TypeDefinition definition) => _wroteMember = false;

        public override void WriteName(PropertyDefinition property)
        {
            if (_wroteMember)
            {
                WriteRaw(";"u8);
            }

            _wroteMember = true;
        }

        public override void WriteEndTelemetry() => WriteRaw("\n"u8);
    }
}
```

The writer's values are written by type: `WriteValue` overloads for text, `bool`, `int`, `long`,
`double`, `decimal`, `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly` and `TimeSpan`,
`WriteEnumName` for an enum's name, and a generic `WriteValue<T>` for any other value that formats to
UTF-8. Each defaults to plain invariant UTF-8; override the ones your format
represents differently (JSON quotes and escapes text, Parquet would store dates as integers). The names
say what a value is, not how one format writes it. `WriteNull` decides what a missing value looks like,
or leaves the member out. `PropertyDefinition.Utf8Name` and `Index` give a writer each member's name and
position without work per telemetry. A writer that buffers on its own (e.g. over `Utf8JsonWriter`)
overrides `GetSpan`, `GetMemory` and `Advance` to refuse direct use, so converters go through the value
methods.

### Writing to a stream

`TelemetrySerialization.Serialize` writes one telemetry, or a sequence taken one at a time, to a stream.
The stream stays yours: it is written and flushed, never closed. To get a string, write to a
`MemoryStream` and read it back:

```csharp
LineOptions options = new();
options.Telemetries.Add<Log>();

using MemoryStream memory = new();

foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(xml, readOptions))
{
    TelemetrySerialization.Serialize(telemetry, memory, options);   // one forward pass, no pipeline
}

memory.Position = 0;
string lines = new StreamReader(memory, leaveOpen: true).ReadToEnd();
```

- `Serialize(Telemetry | IEnumerable<Telemetry>, Stream, options)` writes synchronously;
  `SerializeAsync(Telemetry | IAsyncEnumerable<Telemetry>, Stream, options)` only uses the stream's
  asynchronous methods, so `SerializeAsync(TelemetrySerialization.DeserializeAsync(…), output, options)`
  reads and writes in one pass.
- `SerializeAsync` to a `PipeWriter` writes straight into the pipe's buffers (no copy) and never
  completes it. There is no string target.
- The per-telemetry `SerializeAsync` returns a `ValueTask`: await it once, never concurrently.
- Serializing fails before anything is written for a telemetry type that was not added, and when the
  options lock for a member that cannot be written (its converter only reads, or it has no getter).

### Converters: one list, two directions

A converter reads a value (`Read`) and writes it (`Write`, delegating to the writer). The options it is
added to decide which is called: in deserialize options it reads, in serialize options it writes. Add
your own converter to both when you read and write its type:

```csharp
readOptions.Converters.Add(new MeasureConverter());
writeOptions.Converters.Add(new MeasureConverter());
```

A converter that only reads (no `Write` override) is refused when serialize options lock.

Dates, times and durations have built-in converters both ways: `DateOnly` and `TimeOnly` in the
round-trip form (`2026-11-27`, `13:20:00.0000000`), `TimeSpan` in the constant form
(`1.02:03:04.5000000`). A format registers its own where it differs (XML reads `xs:duration`).

### Enums

Enums are read and written by name by default, through a built-in converter. `[EnumMemberName("Top
break")]` on an enum field gives the text a document uses instead of the C# name. Derive from
`EnumConverter<TEnum>` for your own: it resolves the enum's fields once (names, `[EnumMemberName]`,
flags), and in `EnumForm.Name` or `EnumForm.Number` reads and writes them; a value with no name is
refused rather than written as a number.

```csharp
public sealed class ReasonConverter() : EnumConverter<CuttingReason>(EnumForm.Name)
{
    public override CuttingReason Read(ReadOnlySpan<byte> utf8) => /* tolerant reading */ base.Read(utf8);
}
```

Whether a member's enum is a name or a number is the format's to say, per member, with its own attribute
(`[XmlEnumForm]` reading XML, `[JsonLinesEnumForm]` writing JSON Lines). A `ConverterFactory` that
returns `UsesMember => true` is given the member in `CreateConverter(type, member, options)` and can read
such an attribute. A converter added to the options for the enum type wins over every format's.

### Object converters

Each telemetry type's definition (`TypeDefinition<T>`) writes its telemetries through an
`ObjectConverter<T>`: by default the writer's start, each member (a missing value through `WriteNull`,
otherwise its name and its converter), and the writer's end. An `ObjectConverter<T>` added to the options'
`Converters` replaces that walk for its type, e.g. for a format that routes members to columns. Reading
an object converter is not supported yet.

### Bounded writers

A client that gathers telemetries into collections (for big data, e.g. one file per telemetry type) can write
each one through a bounded writer. Pass a `BoundedTelemetryStream` (over a stream) or a
`BoundedTelemetryPipeWriter` (over a pipe, or `Create` over a stream) in place of a plain target: it counts
telemetries (`Sequence`) and bytes (`BytesWritten`), says when it reaches its bounds (`IsFull`, after a whole
telemetry), and completing it reports the output ready, or abandoned with an exception, through
`OnCompleted`:

```csharp
using BoundedTelemetryStream output = new(file, new TelemetryBounds
{
    TargetSize = 100 * 1024 * 1024,
    LeaveOpen = false,
});

foreach (Telemetry telemetry in telemetries)
{
    TelemetrySerialization.Serialize(telemetry, output, options);

    if (output.IsFull)
    {
        break;   // complete it and start the next output
    }
}

output.Complete();
```

A client's own writers derive from either to add their own behavior. `SerializeOptions.DefaultBounds` holds the
bounds of writers created without their own. Collections themselves are the client's; Forestry.Serialization
defines none.

## Status

Spec 001's four user stories are done ([tasks.md](specs/001-walking-skeleton/tasks.md)): the
synchronous and asynchronous entry points, `Telemetry.Is<T>()` / `Telemetry.AsType<T>()` (a type check and a
checked cast naming both classes when it fails), and policies attached by attribute or by options.
Spec 002's three are done too ([tasks.md](specs/002-reading-context/tasks.md)): the deserialization
context, telemetries of several types nested in one pass with their containment relationships, and XML
attributes and element text as members. Spec 003's three are done too
([tasks.md](specs/003-big-data-orientation/tasks.md)): flat telemetries checked when the options lock, names
in the document declared with the XML package's attributes, and one vocabulary, format and flatten.
Spec 004's three are done too ([tasks.md](specs/004-writing-telemetries/tasks.md)): converters that read
and write, serializing to a stream or pipe through a format's telemetry writer and each type's object
converter, and bounded writers (named collection writers then).
Spec 005's five are done too ([tasks.md](specs/005-json-lines/tasks.md)): converters for enums, dates,
times and durations, StanForD's enums written as StanForD texts, the JSON Lines format, XML enums as
names or numbers and `xs:duration`, and a StanForD document's round trip to JSON Lines.
The policy model is good enough for the POC; its polish
before a release is tracked separately.

Later slices add relationships by keys and references, and telemetries that take their ancestors as
constructor parameters (e.g. a `Log` built with its `Stem`).

## Tests

```bash
dotnet test test/Forestry.Serialization.Tests.csproj
```

The core's tests need no document: definitions, constructor choice, converter resolution, and
writing, proven through a small string test format over a `MemoryStream`.
Flattening is tested through the real XML reader in `Forestry.Serialization.Xml`. Slow performance
tests (trait `Category=Performance`) are left out of a plain `dotnet test` and run as the gate at
the end of every user story: `dotnet test -s Performance.runsettings`.
