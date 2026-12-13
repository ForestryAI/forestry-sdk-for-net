# Data model: Each stem stored once

Entities of [spec.md](spec.md), with the research decisions that shape them. Portable counterparts (constitution C4)
in the last column.

| Entity | Package | Fields | Rules | Portable as |
|---|---|---|---|---|
| `TelemetryIdentification` | Forestry.ADX (abstract) | `Name` | `Name` is the manifest folder: `a-z 0-9 -`; one instance per upload (R11) | an interface with `identify(telemetry)` |
| `TelemetryIdentity` | Forestry.ADX | `Scope` (strings), `Key`, `Fingerprint` (nullable), `IsFollower` | scope parts and key not empty; compared as written (FR-009); a follower's fingerprint is read only when it decides (R11) | a value object |
| `IdentityObserver` | Forestry.ADX (internal) | the scopes in use, the open decisions (key → stored or dropped), the copies counted | the first telemetry of a key decides; the key is recorded and closed when its stem completes; holds no telemetry (R2) | an observer in front of the writer |
| Manifest | blob `manifest/{identification}/{scope}.json` | `version`, `identification`, `scope`, `keys` (key → fingerprints) | version 1; at most `MaxManifestSize`; saved only after every commit (R4, R7, R8) | a JSON document |
| Manifest lease | Blob Storage | lease id, acquired at, last renewed | 15 s, renewed every 10 s; held from a scope's first telemetry to the end (R6) | a lease or lock |
| `UploadedManifest` | Forestry.ADX (result) | `Name`, `Added` (keys), `Saved` | one per manifest touched (R9) | a result record |
| `Stem.ButtLogLength` | Forestry.StanForD.Harvesting | `int` | the first log's `MachineLength`; `0` without logs (R3) | a column |
| `Log.DBH` | Forestry.StanForD.Harvesting | `int` | its stem's `DBH`, copied as the contract and `MachineUserID` are (R2) | a column |
| `FingerprintMismatch` event | Forestry.ADX (`EventSource` `Forestry-ADX`) | identification, manifest name, key, new fingerprint, listed fingerprints, reaction; counter `fingerprint-mismatch` | written when a listed key comes with an unlisted fingerprint; never a credential (R14) | a structured log event and a counter |
| `HarvestingIdentification` | Forestry.ADX.StanForD | `ForestryAI`, `PapiNet`, `StanForD`; each a `MetricIdentification` and an upload rule | as R12's table; set once with `UseIdentification` (R15) | presets |
| `MetricIdentification` | Forestry.StanForD.Harvesting (abstract) | a stem's `Id`, a log's `Id` | StanForD's the default and the only one shipped there; built after the dimensions (R15) | a function from a metric to its id |

## A manifest's life in one upload

```text
          first telemetry of the scope
 (none) ───────────────────────────────► Leased ──read──► Deciding
                                                          │  each stem: copy (count) or new (add key)
                                    any failure ◄─────────┤
                                         │                │ deserialization ended, every commit succeeded
                                         ▼                ▼
                                  Released unsaved      Saving ──► Saved ──► Released
```

- **Leased**: acquired (after waiting, up to `MaxManifestWait`), the blob read, or created empty when missing.
- **Deciding**: new keys and fingerprints are added in memory only.
- **Saving**: Put Blob with the lease id. A failure here leaves the blob as it was (Put Blob replaces the whole blob or
  nothing).

## The decision for the first telemetry of a key

Made by a stem's butt log, or by a stem without logs (R2). The later logs and the stem follow it; the manifest changes
when the stem completes.

| In the manifest | Fingerprint | Decision | Manifest, when the stem completes |
|---|---|---|---|
| key absent | any | new: stored, with its logs | key added with its fingerprint |
| key present | none (identification has none) | copy: dropped, with its logs | unchanged |
| key present | among the key's fingerprints | copy: dropped, with its logs | unchanged |
| key present | not among them | a likely wipe: as `FingerprintMismatch` says (R14) | with `Set`, fingerprint added to the key |

A key recorded earlier in this same upload is in the manifest by then, so a stem repeated inside one document is stored
once. A key whose stem never completes is not recorded (R2, R10).

## Upload options added (Forestry.ADX)

| Option | Default | Meaning |
|---|---|---|
| `CreateIdentification` | none (no identification) | the identification for each upload; `AddHarvesting()` sets `forestry-ai` |
| `MaxManifestWait` | 30 s | how long to wait for a manifest another upload holds (R6) |
| `MaxManifestSize` | 16 MiB | the largest manifest read (R8) |
| `InvalidIdentity` | `Fail` | `IdentityReaction`: `Fail`, `Ignore` (not stored, counted in `UploadResult.Ignored`) or `Set` (stored) (R10) |
| `FingerprintMismatch` | `Set` | a key listed with another fingerprint (a likely wipe): `Fail`, `Ignore` or `Set`; an event is written in each case (R14) |
