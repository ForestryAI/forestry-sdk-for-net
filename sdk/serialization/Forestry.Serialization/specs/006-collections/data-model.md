# Data Model: Collections

Entities of spec 006 and their states; members in [contracts/public-api.md](contracts/public-api.md).

```
TelemetryEnumeration (one document)                    ← every telemetry of the document points to it
  Id, State
  values (named, typed keys)
    [collections key] ─► TelemetryCollectionSet (the document's set)
                           ├─ TelemetryCollection  group "Stem", seq 1   state Sealed   ─┐
                           ├─ TelemetryCollection  group "Log",  seq 1   state Sealed    ├─► buffers (from the factory:
                           └─ TelemetryCollection  group "Log",  seq 2   state Open     ─┘   memory or file)

TelemetryCollectionGrouping ── GroupOf(telemetry) ──► TelemetryCollectionGroup  (name, accepted types, holes)
   └ custom: TelemetryCollectionGroupKey<TTelemetry> ── key.Write($"{…:yyyy-MM}/{…}") ──► cached group by text
```

## TelemetryEnumeration

| Field | Meaning |
|---|---|
| Id | Version 7 GUID |
| State | `Running` → `Completed` or `Abandoned`; ended once |
| Values | Named, typed keys (`EnumerationPropertyKey<T>`); collecting keeps a `TelemetryCollectionSet` per options instance |

- Created by `TelemetryBuilder` per deserialize enumeration, or by `TelemetryEnumeration.Begin()`.
- Every telemetry built in it, and every shallow copy handed out, refers to it.
- Not thread-safe: one enumeration, one consumer.

## TelemetryCollectionGroup

| Field | Rule |
|---|---|
| Name | Path-safe: letters, digits, `-`, `_`, `.`, `=`, and `/` between non-empty segments; no `..`; not empty |
| TelemetryTypes | Accepted exact types; empty: any (`Any`); exactly one for `FromType` |
| Holes | The holes of the interpolated key that formed the name, in order: (format or null, text, value type); empty for the built-ins |

- Value equality on name, types and holes.
- A key's written text is the group's identity and name; the key caches one group per text.
- `Accepts<T>()` compares the exact type, never a base type.

## TelemetryCollection

| Field | Meaning |
|---|---|
| Group | The group it belongs to |
| Sequence | 1, 2, … within its group in this document |
| TelemetryTypes, Contains<T>() | Exact types written, in order of first appearance |
| Count, CountOf<T>() | Whole telemetries written, in total and per exact type |
| BytesWritten | Bytes the format wrote (uncompressed): what limits count |
| Size | Bytes in the buffer (compressed when the format compresses): what an upload sends |
| Format | Content type, extension, content encoding |
| State | See below |
| SealedAt | UTC time of the seal |

```
Create ─► Open ──full──► Sealed ─┐
            │                    │ enumeration completed: seal the open ones, factory marks ready
            └────────────────────┴─► Ready ─► handler ─┬─ Keep ─► Kept
            │                    │                     └─ Delete ─► Deleted
            └─ enumeration abandoned (from Open or Sealed) ─► Deleted
```

- A telemetry is never split between collections; telemetries are in serialize order.

## TelemetryCollectionSet (the document's set)

| Field | Meaning |
|---|---|
| EnumerationId | The enumeration it belongs to |
| Groups | Groups with at least one collection, in order of first use |
| InGroup(group) | A group's collections, by sequence |
| Count, Size | Totals over its collections |

## FileTelemetryCollectionFactory on disk

| Folder | Holds | At `Recover` |
|---|---|---|
| `pending/{enumeration id}/` | Collections of a document being read | Deleted |
| `ready/{enumeration id}/` | A completed document's collections and `collections.json` | Rebuilt as one set, handed to the handler |
| `kept/{enumeration id}/` | Collections a handler kept | Left alone |

Files: `{group name}.{sequence}{extension}`, a group name's `/` segments as folders.
