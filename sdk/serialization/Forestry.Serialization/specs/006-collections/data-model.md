# Data Model: Collections

Entities of spec 006 and their states; members in [contracts/public-api.md](contracts/public-api.md).

## TelemetryEnumeration

State shared by all telemetries of one enumeration (R68, R69).

| Field | Meaning |
|---|---|
| State | `Running` → `Completed` or `Abandoned`; ended once |
| Properties | Bag keyed by `Type` (as `PipelineMessage`); collecting keeps a collector per options instance |
| End callbacks (internal) | Registered by collectors; called synchronously or asynchronously at the end |

- Created by `TelemetryBuilder` per deserialize enumeration, or by `TelemetryEnumeration.Begin()`.
- Every telemetry built in it, and every shallow copy handed out, refers to it.
- Not thread-safe: one enumeration, one consumer.

## Collector (internal)

One per (enumeration, serialize options) (R72).

| Field | Meaning |
|---|---|
| Open | group → open collection; group = (partition key) when types are mixed, (telemetry type, partition key) when separated |
| Held | Collections sealed on their limits, waiting for the enumeration's end, in sealing order |

## Collection (internal) and its states

```
            OpenWrite
               │
             Open ──full──► Sealed (held) ─┐
               │                           │ enumeration completed
               └─enumeration completed─► Sealed ─► Ready ─► handed to the handler
               │                           │                     ├─ Keep() ─► Kept
               └─enumeration abandoned─────┴─► Deleted           └─ Dispose ─► Deleted
```

- A telemetry is never split between collections; a collection holds whole telemetries only, in
  serialize order.
- Validation: limits from `CollectingOptions.Limits`; group fixed at open; types separated when
  `SeparateTelemetryTypes` is true, or null and the format has one schema per output; `false` with
  such a format refused.

## CollectionKey

| Field | Rule |
|---|---|
| TelemetryType | The telemetry's type name when types are separated; null when mixed |
| PartitionKey | Null, or a path-safe text (`/` separates folders; empty, `..` and invalid path characters refused) |
| Unique | Version 7 GUID, so keys sort by creation |

## SealedCollection (handle)

| Field | Meaning |
|---|---|
| Key | Where the store keeps it |
| TelemetryTypes | The types it holds, in order of first appearance |
| PartitionKey | From the key |
| Format | Media type, file extension, content encoding (e.g. `application/jsonl`, `.jsonl.gz`, `gzip`) |
| Size | Stored bytes (compressed when the format compresses) |
| TelemetryCount | Whole telemetries written |
| SealedAt | UTC time of the seal |

Owns the stored bytes once handed to the handler: `Keep()` keeps them, disposing deletes them unless
kept, never disposing keeps them.

## CollectionStore states on disk (FileCollectionStore)

| Folder | Holds | After a crash (`Recover`) |
|---|---|---|
| `open/` | Being written | Deleted |
| `sealed/` | Sealed, enumeration not completed | Deleted |
| `ready/` | Enumeration completed, not yet handled | Returned for the handler |
| `kept/` | Kept by a handler | Left alone |

Below each: `[{telemetry type}/]{partition key}/{key}{extension}`, the type folder and name prefix only
when types are separated.
