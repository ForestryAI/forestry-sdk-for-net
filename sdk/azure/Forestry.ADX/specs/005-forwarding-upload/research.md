# Research: Upload Forwarding documents

Decisions for [plan.md](plan.md). Agreed by the developer, 2026-12-21.

| # | Decision |
|---|---|
| R1 | Forwarding gets the same three public types as Harvesting |
| R2 | The folder and name rules are shared, not copied |
| R3 | Forwarding's manifests have names of their own |
| R4 | Object ends are identified telemetries with a marked key |
| R5 | Times in keys and fingerprints are written in UTC |
| R6 | StanForD's identification keeps one manifest per machine |
| R7 | `Forwarding.kql` follows `Harvesting.kql` |
| R8 | The upload sample can upload Forwarding documents |

## How an upload runs

Nothing changes in Forestry.ADX. The bridge gives it a second set of rules:

```text
 fpr document
      │
      ▼
 AddForwarding() ──▶ PartialLoad, ObjectEnd        Forestry.StanForD.Forwarding (exists)
      │
      ▼
 ForwardingIdentification ──▶ new, or a copy?      new, in the bridge
      │ new                       │ copy: counted, not stored
      ▼
 ForwardingBlobDefinition ──▶ which folder?        new, in the bridge
      │
      ▼
 partial-load/year=…/month=…/day=…/contract=…/…    Forestry.ADX (exists)
 object-end/  year=…/month=…/day=…/contract=…/…
```

## Tried before planning

A throwaway version ran all 217 masked documents against Blob Storage in memory (2026-12-21):

| Identification | Order | Partial loads | In blobs | Object ends |
|---|---|---|---|---|
| Forestry AI | oldest file name first | 371 | 208 | 5 |
| Forestry AI | reversed | 371 | 114 | 5 |
| Forestry AI | shuffled | 371 | 117 | 5 |
| StanForD | all three | 371 | the same | 5 |

- Amounts the machine did not give came out as `null` without any new code.
- Each run took 1-3 seconds, so the tests can use every document where the files are present.
- Each document's new loads make one blob, so documents uploaded in order make many small blobs (spec, edge cases).

## R1 - The same three public types as Harvesting

- **Decision**: `ForwardingUpload`, `ForwardingBlobDefinition` and `ForwardingIdentification`, with the same members as
  Harvesting's.
- **Rationale**: Someone who knows one knows the other (spec, driving needs).
- **Alternative**: One `StanForDUpload` for every message, choosing by the document's root. Rejected: options read one
  kind of document at a time (StanForD spec 004), and the caller knows what they send.

## R2 - Folder and name rules are shared

- **Decision**: What `HarvestingBlobDefinition` does privately, checking the contract, building the path and cleaning the
  machine's name, moves to an internal `ContractPartitions` and `MachineName`. Both definitions use them.
- **Rationale**: A copy would drift, and a changed name stores documents twice.
- **Check**: Harvesting's tests pass unchanged (SC-004).

## R3 - Manifests of their own

- **Decision**: The manifest folders are `manifest/forestry-ai-forwarding/` and `manifest/stanford-forwarding/`.
- **Rationale**: Harvesting's Forestry AI manifests are also named by contract and machine user id. A harvester and a
  forwarder with the same user id would then share a manifest and wait for each other.
- **`Name`**: `ForwardingIdentification.Name` is this folder name, as Harvesting's is.

## R4 - Object ends

- **Decision**: An object end is identified by itself, not a follower of a load, in its loads' manifest. Its key starts
  with `end_`, which no load key does, since they are digits:

  | Identification | Partial load's key | Object end's key |
  |---|---|---|
  | Forestry AI | `54863_1` | `end_1_2026-04-23T05:17:56.0000000Z` |
  | StanForD | `54863_1` | `end_1` |

- **Rationale**: One manifest per document means one lease. The end date is in Forestry AI's key, not its fingerprint: a
  fingerprint that differs is reported as a likely wipe, and a new end date is not one.
- **No fingerprint** for object ends.

## R5 - Times in UTC

- **Decision**: The unloading time and the end date are written in UTC in the round-trip format (`O`).
- **Rationale**: The same moment written with another offset must still be a copy.

## R6 - StanForD's manifest

- **Decision**: One manifest per machine. Harvesting splits by 100,000 stem keys (spec 003, R8); that does not work here,
  since some machines use dates as load keys, and every load would get a manifest of its own.
- **Limit**: `MaxManifestSize` (16 MiB) fails the upload rather than use more memory. The
  samples' largest manifest takes 18 bytes for each key (107 keys, 1,927 bytes), so a machine reaches the limit after
  some 900,000 partial loads. With Forestry AI's fingerprint it is 64 bytes for each key, some 260,000 for one contract.
- **Alternative**: Split by month of unloading. Rejected: StanForD's documentation names no date as part of the identity.

## R7 - `Forwarding.kql`

- **Tables**: `PartialLoads` and `ObjectEnds`, every member a column. `LoadKey` and `LoadNumber` are `long`; amounts and
  counts can be null.
- **Functions**:

  | Function | One row per | Kept |
  |---|---|---|
  | `UniquePartialLoads()` | contract, machine user id, load key, partial load key, object key, location key, delivery key, unloading time | the latest document's |
  | `UniqueObjectEnds()` | contract, machine user id, object key | the latest document's |

- As Harvesting's, they group by named columns, never by `Id`, whichever identification the upload used.
- **If the fingerprint changes** (spec, Open 1), `UniquePartialLoads()` changes with it.

## R8 - The upload sample

- **Decision**: `samples/stanford/upload` gets `--message forwarding`; Harvesting stays the default.
- **Rationale**: The check on a real cluster (SC-003) needs a way to upload the documents, and a new user sees that only
  one call differs.

## R9 - The unloading time stays in the fingerprint

- **Decision** (developer, 2026-12-22): Forestry AI's fingerprint keeps the unloading time, after a comparison with
  papiNet's practice.
- **papiNet's practice**: a copy has the same machine, object and load key, and a whole load is decided at once. Nothing
  tells a reused load key from a copy. On the 217 masked documents this also gives 371 partial loads.
- **Rationale**: Forestry AI's identification uses the machine user id, which stays the same when a computer is wiped,
  so it needs a check of its own. Object, location and delivery are the same for 4,032 of 14,148 pairs of different
  loads; with the unloading time, for none. Without it, new loads could be lost and nothing would say so.
- **Risk accepted**: StanForD gives the time to the load, not to each partial load. A machine that changed it in a later
  document would have the load's earlier partial loads stored, and counted by `UniquePartialLoads()`, twice. In the
  samples, 55 of 242 loads have several partial loads, and none changes its time or gains a partial load later.
