# Research: Each stem stored once

Decisions behind [plan.md](plan.md). Each gives the decision, why, and what else was weighed. Found while
planning (code read 2026-12-11) unless a source is named.

## R1 - Where the identity step sits: an observer in front of the writer

- **Decision**: An internal `IdentityObserver` wraps the upload's `TelemetryObserver` (spec 001): it hears every
  telemetry first and passes on only those to be stored. Without an identification configured, the client uses the
  `TelemetryObserver` alone, as today.
- **Order inside**: the blob definition's partition is asked first. A telemetry it ignores (`Ignored`) never reaches
  the manifest: otherwise a stem could be recorded as stored without being stored, and every later copy dropped (a
  loss).
- **Why**: #191 names it, and it keeps the writer unaware of copies (FR-002). The writer (JSON Lines now, Parquet later)
  is unchanged.
- **Alternatives**:
  - A deserialization policy (Forestry.Serialization) dropping copies. Rejected: a policy cannot await a lease or a
    blob read, and identification is a storage concern, not a reading one.
  - The identity as its own observer in the deserialization's list, before the `TelemetryObserver`, able to stop the
    observers after it (developer, 2026-12-11). Rejected: **observers stay loosely coupled.** In .NET's observer
    pattern each subscriber hears every telemetry and none decides for another; one observer skipping the rest would be
    a tight coupling that surprises anyone who knows the pattern (Forestry.Serialization calls every observer in turn,
    and a throw only ends the reading for all). Coupling that is meant to be tight is written as wrapping: the identity calls
    the next observer itself, as Forestry.Core's pipeline policies call `next`.

## R2 - The butt log decides; nothing is held

```text
document order   Stem 139323 opens ─ Log 1 (butt) ─ Log 2 ─ Log 3 ─ Stem 139323 completes ─ Log 1 (butt) of 139324 …
telemetries                          Log 1          Log 2   Log 3   Stem 139323            Log 1 …
observer                             decide ──────► follow  follow  follow, record key     decide …
writer                               stored or dropped as decided, one telemetry at a time
```

- **Decision**: the first telemetry of a key decides: copy, new, or a likely wipe (R14). For a stem with logs that is
  its butt log, since Forestry.StanForD.Harvesting completes a stem after its logs; for a stem without logs, the stem
  itself. The decision is kept for that key until its stem completes: the later logs and the stem follow it, passed
  on or dropped as they come. Nothing is held (developer, 2026-12-13).
- **The butt log carries the whole fingerprint**: in a document a stem's `StemKey`, `StemNumber` and `DBH` come before
  its first `Log`, so when the butt log completes they are known. `Log` already has `StemKey`, `StemNumber` and
  `MachineLength`; it gains `DBH`, copied from its stem as the contract and `MachineUserID` are (FR-015). Forestry AI's
  fingerprint from the butt log, `StemNumber:DBH:MachineLength`, is the same as from its stem,
  `StemNumber:DBH:ButtLogLength` (R3), so copies match whichever telemetry decides.
- **The key is recorded when its stem completes**, not when the butt log decides. A document cut inside a stem then
  leaves its key out of the manifest, and a later complete copy stores the stem rather than dropping it as a copy (its
  logs are then stored twice, which `UniqueLogs()` counts once): a duplicate, never a loss. A stem repeated inside one
  document is recorded by the time its second butt log comes, so it is a copy.
- **A key still open when the document ends** (a stem that never completed): an invalid identity (R10).
- **Memory**: one open decision per key whose stem has not completed: one at a time in a well-formed document (C3).
- **Without a fingerprint** (`stanford`, `papinet`) the same: the butt log decides by its key alone.
- **Alternatives**: holding a stem's logs until the stem completes, then deciding with the stem (this plan until
  2026-12-13). Rejected: nothing needs holding once the butt log carries the fingerprint, and logs reach the writer
  without delay. Deciding at the stem and letting logs pass before it: rejected, a copy's logs would already be
  written.

## R3 - The fingerprint's length: `ButtLogLength` on the stem, `MachineLength` on the butt log

- **Decision**: `Stem.ButtLogLength` (Forestry.StanForD.Harvesting), the butt log's `MachineLength`, set by the log
  policy when a stem's first log completes; `0` for a stem without logs, as other unset `int` members are. The butt log
  gives the same length as its own `MachineLength` (R2).
- **The butt log is the first**: in the masked samples, in all 90,374 stems with logs the first `Log` has the lowest
  `LogKey`, and every log has one `LogMeasurement`, category `Machine`.
- **Which length: M1.** `MachineLength` is StanForD's M1, the machine's own measurement (`logMeasurementCategory`
  "Machine"). StanForD has two more: M2, measured manually by the operator ("Operator"), and M3, by a quality
  controller (a third party). Only M1 sets `MachineLength`, so the fingerprint is always the machine's length; M2 is
  ignored for now (#109), and M3 is not expected in Harvesting documents. A copy of a stem repeats its M1, while an
  M2 or M3 measurement could differ between documents, so neither belongs in the fingerprint.
- **Why on the stem too**: a stem without logs decides on its own, and `UniqueStems()` groups by the same column
  (clarified 2026-12-11).

## R4 - The manifest blob

- **Decision**: one JSON blob per scope: `manifest/{identification}/{scope}.json` in the upload's container.
  Schema version 1:

  ```json
  {
    "version": 1,
    "identification": "forestry-ai",
    "scope": ["03687424", "14136"],
    "keys": {
      "139323": ["15:322:430"],
      "139324": ["16:288:550"]
    }
  }
  ```

  Each key holds its fingerprints (more than one after a wipe, US2); an identification without fingerprints writes
  `[]`. The scope is kept as written, so a blob name never has to be decoded.
- **Reading the example** (`forestry-ai`, R12):

  | Part | Value | Meaning |
  |---|---|---|
  | `scope` | `["03687424", "14136"]` | `OperationalContractNumber`, `MachineUserID`: one contract on one machine user |
  | key | `"139323"` | the stem's `StemKey` |
  | fingerprint | `"15:322:430"` | `StemNumber` 15, `DBH` 322, `ButtLogLength` 430, joined with `:` |

  Only stems are in a manifest. A stem's butt log decides for it (R2), its other logs and the stem follow, and the key
  is recorded when the stem completes; a log has no entry of its own.
- **Why a list of fingerprints, worked through**:
  1. The same document is uploaded again: stem `139323` comes with `15:322:430`, already listed, so it is a copy and is
     dropped with its logs (FR-003).
  2. The machine's computer is wiped and its stem keys start again: a new tree comes as `139323` with `3:251:370`. The
     key is listed, the fingerprint is not, so a diagnostic event is written and, by default, the stem is stored with
     its logs and the fingerprint added (R14; the upload may instead fail or leave the stem out):

     ```json
     "139323": ["15:322:430", "3:251:370"]
     ```

  3. That second document is uploaded again: `3:251:370` is now listed, so it is a copy.

  Without a fingerprint (`papinet`, `stanford`) a key holds `[]` and every repeat of it is a copy (US2 scenario 3).
- **Size**: about 25 bytes per key with a fingerprint: 6,024 stems of 03687424 make about 150 KB. Plain JSON, readable in
  the Azure portal when checking an upload; the version allows a compact form later. Read with `JsonDocument` into a dictionary, changed in memory and written whole; a forward-only `Utf8JsonReader` read, saving the parsed copy near `MaxManifestSize`, is on the board as a possible improvement (#216, 2026-12-13).
- **How many stems a scope holds: measured on eight contracts, no statistics.** Unique stem keys per contract and
  machine user in the masked samples (measured 2026-12-13; contract from the sample folder, the document's first
  `MachineUserID`):

  | Contract | Unique stems | Manifest, about |
  |---|---|---|
  | 03700739 | 108 | 3 KB |
  | 03686400 | 873 | 22 KB |
  | 03700740 | 1,690 | 42 KB |
  | 03686401 | 2,986 | 75 KB |
  | 03700738 | 3,832 | 96 KB |
  | 03687424 | 6,024 | 150 KB |
  | 03690497 | 7,473 | 187 KB |
  | 03693568 | 12,619 | 315 KB |

  12,619 is taken as a large contract for one machine (developer, 2026-12-13); no figures from the industry were
  found. `MaxManifestSize` (16 MiB, R8) allows about 670,000 keys at 25 bytes, some 50 times the largest, and a scope
  past it fails its upload, naming the manifest, rather than breaking bounded memory. Numbers from real uploads (the
  `Added` count of `UploadResult.Manifests`, R9) should confirm the default.
- **A larger version than the client knows** fails the upload, naming the version (spec edge case).
- **Alternatives**: key ranges (#191): stem keys are compared as text (FR-009), so a range such as 139000-139999 has no
  meaning Forestry.ADX can rely on, and after a wipe one key needs more than one fingerprint, which a range cannot
  hold; gzip: saves space but hides the content for a size that does not need it.

## R5 - Blob names for scopes: escaped, never merged

- **Decision**: each part of a scope is escaped, then the parts are joined with `-`. Characters `a-z A-Z 0-9 .` stay;
  every other character becomes `=` and its UTF-8 bytes in hex (`-` is `=2D`, `=` is `=3D`, `ö` is `=C3=B6`, a space
  `=20`). The result uses only blob names' characters (spec 001, constitution C2) and maps every scope to its own name.
- **Example**: contract `03687424`, machine user id `Skördare 7/B` → `manifest/forestry-ai/03687424-Sk=C3=B6rdare=207=2FB.json`.
- **Why not spec 001's mapping** (letters lose their marks, others become `-`): it merges `Skördare 7/B` and
  `Skordare-7-B` into one name, and a merged manifest would need several scopes per blob. Escaping is simpler and
  exact. **Changes the spec**: FR-004 and its edge case (updated with this plan).
- **Alternatives**: a hash of the scope. Rejected: names nobody can read in the portal.

## R6 - Leases: acquire, renew in the background, release

```text
upload A  ─acquire─┬─read─ decide … decide ─commit─ save ─release─►
                   └ renew every 10 s ─────────────────────┘
upload B             ─acquire? 409 LeaseAlreadyPresent ─ wait ─ … ─acquire─ read (A's saved manifest) …
```

- **Decision**: Blob Storage's Lease Blob (`comp=lease`):
  - **Acquire** with a 15-second duration when the first telemetry of a scope arrives. A missing manifest blob is first
    created empty (Put Blob, `If-None-Match: *`; a 409 `BlobAlreadyExists` from a parallel upload is fine).
  - **Renew** all held leases every 10 seconds on one background timer per upload, and once more right before the
    commits and before each save.
  - **Release** at the end, saved or not.
  - **Writes** carry `x-ms-lease-id`, so only the holder can save.
- **Waiting**: a 409 `LeaseAlreadyPresent` is retried after 250 ms, doubling to at most 2 s, until
  `UploadOptions.MaxManifestWait` (30 s by default, clarified 2026-12-11) has passed; then the upload fails with a
  `TimeoutException` naming the manifest, nothing committed (FR-007). Waiting pauses the deserialization, since it
  happens in `OnNextAsync` (spec 001, R18).
- **A lost lease** (renewal refused: 409 `LeaseIdMismatchWithLeaseOperation` or `LeaseNotPresentWithLeaseOperation`)
  fails the upload before its commits; after them, the manifest is not saved (duplicates, never a loss: R7).
- **Why 15 seconds**: the shortest lease; a crashed holder blocks others no longer than that.
- **Alternatives**: an infinite lease (a crash would block the scope until broken by hand); optimistic `If-Match` on the
  manifest without a lease (two uploads would both commit the same stems before one of them failed to save).

## R7 - Order of saving and what a failure leaves

| Failure | Blobs | Manifest | Next upload of the same document |
|---|---|---|---|
| before the commits | none committed | released unsaved | stores the stems |
| during the commits (one refused) | some committed | released unsaved | stores them again: duplicates |
| after the commits, before or during the save | all committed | released unsaved | stores them again: duplicates |
| after the save | all committed | saved | stores nothing |

- **Decision**: save the manifests only when every commit succeeded; otherwise release them unsaved (FR-008). Spec 001
  reports a refused commit in the result without throwing; here it also leaves the manifests unsaved, said in the
  result (R9).
- **Why**: the other order (save, then commit) loses stems when the commit fails; this order only duplicates them, and
  `UniqueStems()` still counts each once.

## R8 - Scopes that never close

- **Decision**: Forestry.ADX takes the scope as the identification gives it and does not split manifests itself. An
  identification whose natural scope never closes puts a block of keys into its scope. StanForD's: `MachineKey` and the
  stem key's block of 100,000 (`StemKey / 100000`), so one manifest holds at most 100,000 keys (about 2 MB).
- **A guard**: a manifest larger than `UploadOptions.MaxManifestSize` (16 MiB by default) fails the upload, naming it,
  so memory stays bounded whatever an identification does (C3).
- **Why**: blocks of numbers are the identification's knowledge, not Forestry.ADX's (FR-009: keys are text there).
  Forestry AI's scope closes with the contract and papiNet's with the object, so they need no block.

## R9 - The upload result

- **Decision**: `UploadResult.Copies`, by telemetry type, beside `Ignored` (FR-011); and `UploadResult.Manifests`, one
  entry per manifest touched: its name, how many keys it gained, and whether it was saved.
- **Two reasons for not storing** (developer, 2026-12-13): `Ignored` (renamed from `LeftOut`) counts telemetries not
  stored by choice: no partition from the blob definition, or an `Ignore` reaction (R10, R14). `Copies` counts those
  not stored because they were stored before. A likely wipe handled with `Ignore` is ignored, not a copy.
- **Why**: a user seeing fewer stems than the document holds can tell copies from ignored telemetries, and a manifest
  left unsaved (R7) is visible.

## R10 - Telemetries the identification cannot place

- **Decision**: `UploadOptions.InvalidIdentity`: `Fail` (the default), `Ignore` (not stored, counted in `UploadResult.Ignored`) or `Set` (stored), the
  `IdentityReaction` of R14. Applies to a telemetry the
  identification returns nothing for, and to a key still open when the document ends (a stem that never completed,
  R2). For an open key, `Fail` fails the upload, nothing committed; `Set` and `Ignore` cannot take back the logs
  already passed on, so they stay stored and the key is not recorded, and `Ignore` applies only to what comes after.
- **The name: `InvalidIdentity`** (developer, 2026-12-13; `Unidentified` until then): it covers a missing key part,
  a type the identification has no rule for (the identification and the blob definition disagree) and followers whose
  identified telemetry never came. `InvalidIdentity`, not `InvalidIdentification`: an identification is the rule
  (`TelemetryIdentification`, e.g. `forestry-ai`), an identity is what it gives one telemetry (`TelemetryIdentity`),
  and it is one telemetry's identity that is invalid. The terms are listed in spec.md's Key Entities.
- **Why `Fail`**: in Harvesting it cannot happen with a well-formed document (logs are inside stems, a stem always has a
  key), so when it does, something is wrong and nothing should be committed.

## R11 - The identification abstraction

- **Decision**: an abstract `TelemetryIdentification` in Forestry.ADX, implemented by the bridge, with a name (the
  manifest folder) and one method returning a `TelemetryIdentity` or null:

  | Telemetry | Returned | Used by the observer |
  |---|---|---|
  | a stem | `TelemetryIdentity.Identified(scope, key, fingerprint)` | decides if its key is not open (no logs), otherwise follows; records the key and closes it |
  | a log | `TelemetryIdentity.Follows(scope, key of its stem, fingerprint)` | decides if its key is not open (the butt log), otherwise follows |
  | neither | null: an invalid identity (R10) | |

  A log's fingerprint is the one its stem would give, computed from the log (Forestry AI's: `StemNumber:DBH:MachineLength`);
  it is read only when the log decides, so the identification needs no state to tell the butt log from the others.

  One instance per upload (`UploadOptions.CreateIdentification`, like `CreateBlobDefinition`), so it may cache.
- **Why**: Forestry.ADX knows no standard (constitution A1); the scope, key and fingerprint are all strings, compared as
  written (FR-009).

## R12 - The three Harvesting identifications (Forestry.ADX.StanForD)

Each identification is one choice for both the reading and the upload (R15): the metrics' `Id`, and the scope, key and
fingerprint the upload decides copies by.

| Name (folder) | Stem `Id` (a log adds `_{LogKey}`) | Scope | Key | Fingerprint |
|---|---|---|---|---|
| `forestry-ai` | `{MachineUserID}_{OperationalContractNumber}_{StemKey}` | `OperationalContractNumber`, `MachineUserID` | `StemKey` | `StemNumber:DBH:ButtLogLength` |
| `papinet` | `{MachineKey}_{ObjectKey}_{StemKey}` | `MachineKey`, `ObjectKey` | `StemKey` | none |
| `stanford` | `{MachineKey}_{StemKey}` | `MachineKey`, `StemKey / 100000` | `StemKey` | none |

- **Default**: `forestry-ai` (FR-016); a user chooses another with
  `options.AddHarvesting(h => h.UseIdentification(HarvestingIdentification.PapiNet))`.
- **Counts**: on the 20 documents of 03687424 each gives 6,024 stems and 16,659 logs (measured 2026-12-11).
- **The `Id` and the manifest agree**: scope and key together are the `Id`'s parts (StanForD's adds only the block of
  R8), so a stem the upload treats as new has an `Id` no stored stem of that identification has.
- **Forestry AI's `Id` reads from the right**: `MachineUserID` may hold `_` (StanForD's `UserIDType` allows it), but the
  stem key and log key are digits and the contract is digits too (Forestry.ADX.StanForD fails any other, StanForD
  spec 003 R32), so the parts are found from the right and two `Id`s never read alike. An empty contract (allowed
  with a warning) gives `H9__619254`, still unambiguous. Built with `Identification.Delimiter`; not with
  `Identification.Create`, whose keys are `int` and would lose the contract's leading zero (`03687424`).
- **`MachineUserID` in Forestry AI's scope, not only in its key**: a manifest holds one machine's keys, and two
  machines on one contract would have their own manifests and leases (R6) and upload without waiting for each other.
  In practice one contract is likely harvested by one machine (developer, 2026-12-13; **to be confirmed with the
  industry**), so the scope is in effect the
  contract; keeping `MachineUserID` in it costs nothing and covers a contract that does get a second machine. StanForD spec 003 (R25) had Forestry AI pass `MachineUserID` as a *machine reference* with the
  contract left out of `Id`; Forestry AI's `Id` holds the contract again (developer, 2026-12-13), now as this
  identification's choice and not Forestry.StanForD's.

## R13 - Testing

- **Fake Blob Storage** (spec 001's fixture) gains Put Blob, Get Blob and Lease Blob, with Blob Storage's lease rules
  (one holder, expiry, writes needing the lease id) and a test clock.
- **Time**: the client's waits and renewals use a `TimeProvider`, internal and replaced in tests, so no test sleeps.
- **Bridge**: the masked samples, uploaded in order, reversed and shuffled (SC-001); the simulated wipe of `KustoTests`
  (SC-002).
- **Real cluster** (SC-005): the quickstart's manual part, with spec 001's setup.

## R14 - A likely wipe: the reaction and its diagnostic event

- **What is detected**: a stem whose key is in its manifest (or earlier in the same upload) and whose fingerprint is
  not. With a fingerprint that never differs between copies (spec, fingerprint table), that is a **likely wipe**: the
  machine's computer was wiped and its stem keys started again. Likely, not certain: it can also be a copy whose
  fingerprint failed to match. One stem cannot tell the two apart.
- **Only an identification with a fingerprint can see it.** Of R12's three, that is `forestry-ai`. For `stanford` and
  `papinet` a reused key is a copy, whatever its values (US2 scenario 3), so a wipe cannot be detected: the stems
  felled after it whose keys were used before are dropped as copies, silently (the spec's "a real stem is dropped").
  Whether a wipe also gives the machine a new `MachineKey`, which would put its stems in new scopes and avoid the loss,
  is not known. This is a limit of those interpretations, stated in the READMEs (FR-014), not something Forestry.ADX
  can repair without a fingerprint.
- **Decision**: on a likely wipe Forestry.ADX writes a diagnostic event and reacts as `UploadOptions.FingerprintMismatch` says
  (developer, 2026-12-11):

  | `FingerprintMismatch` | The stem and its logs | The manifest |
  |---|---|---|
  | `Set` (default) | stored as a new stem (US2) | the fingerprint is set beside the key's others |
  | `Ignore` | not stored, counted in `UploadResult.Ignored`: they are not copies, their fingerprint differs | unchanged |
  | `Fail` | the upload fails with `InvalidDataException`, naming the manifest and the key; nothing committed (R7) | released unsaved |

  `Set` is the default because losing felled timber is worse than a duplicate (US2). `Fail` is for a caller who
  wants a person to look before anything is stored; `Ignore` for one who trusts the key alone for a time, without
  changing identification.
- **The reactions** (developer, 2026-12-13): one enum, `IdentityReaction { Fail, Ignore, Set }`, for both `FingerprintMismatch`
  and `InvalidIdentity` (R10): `Fail` ends the upload with nothing committed, `Ignore` leaves the telemetry out, `Set`
  stores it and sets its key or fingerprint in the manifest where it has one. Fewer words than store, leave out,
  accept or decline. `Ignore` here leaves a telemetry out, as `UnmatchedOccurrence.Ignore` drops an element in
  Forestry.StanForD.Harvesting; `PolicyReaction.Ignore` (Forestry.StanForD) keeps the value and says nothing. The
  `FingerprintMismatch` event is written with every reaction, so an `Ignore` is never silent. The event is written with every reaction, before it. An `EventSource` named
  `Forestry-ADX`, event `FingerprintMismatch`, with the identification's name, the manifest's name (the escaped scope, R5), the
  key, the new fingerprint, the fingerprints already listed and the reaction; and an incrementing event counter `fingerprint-mismatch` for
  dashboards. The same pattern as Forestry.Raindrop's `IdentityCreationRateOverflow`.
- **The name: `FingerprintMismatch`** (developer, 2026-12-13; `KeyReused` until then, for the option, the event and the
  counter `key-reused`): it names what is seen, a listed key with a fingerprint the manifest does not hold, not its
  likely cause. `Wipe` would state a cause that a corrected measurement also gives; `AdditionalFingerprint` fits only
  `Set`, while the event is written with every reaction. `KeyReused` misled: under `stanford` and `papinet` a key used
  again is a copy and writes nothing, so the event exists only where an identification has a fingerprint.
- **When it is not written**: a fingerprint already listed (a copy), and identifications without fingerprints (a
  repeat is always a copy; nothing can be said).
- **Why a reaction and an event**: both readings are rare and both matter: a wipe wrongly declined loses timber, a
  failed fingerprint wrongly accepted stores a duplicate. Spec 003's evidence for the fingerprint is one machine and a
  simulated wipe, so real occurrences are the first data to check it against. An event costs nothing when nobody
  listens.
- **Telling a wipe from a failed fingerprint (later)**: the identification sees the whole upload (one instance per
  upload, R11) and knows its keys are numbers, which Forestry.ADX does not (FR-009). Signals it could report with the
  event: the document's stem keys lie below the highest key already in the manifest (the counter went back); many
  reused keys in one document rather than one; stem numbers starting again. None is checked against a real wipe yet,
  so for now the event reports the reused key, and the reaction is the caller's.
- **What it holds**: a contract number and a machine user id (the scope), never a token, header or SAS (constitution,
  credentials rule).
- **First diagnostics of Forestry.ADX**: spec 001 left diagnostics to a later extension; this one event is added now
  because the feature cannot be judged without it. Other events wait for that extension.
- **Alternatives**: a count in `UploadResult` (seen only by the caller of that upload, not by monitoring across
  uploads); logging through `ILogger` (a dependency the client does not take today).

## R15 - One setting for the `Id` and the upload

- **Decision** (developer, 2026-12-13): the identification is set once, in Forestry.ADX.StanForD, and configures both
  sides of an upload:

  | Side | Package | What the identification sets |
  |---|---|---|
  | reading | Forestry.StanForD.Harvesting | `HarvestingOptions.MetricIdentification`: how `Stem.Id` and `Log.Id` are built |
  | upload | Forestry.ADX | `UploadOptions.CreateIdentification`: scope, key and fingerprint (R11) |

  `UseIdentification(HarvestingIdentification)` on the bridge's `UploadOptions` sets both: the deserialization options
  it creates get the `MetricIdentification`, and `CreateIdentification` gets the rule. `AddHarvesting()` uses
  `forestry-ai`. Setting `CreateIdentification` directly stays possible in Forestry.ADX (it knows no standard) but
  leaves the `Id` as it was; the README says to use `UseIdentification`.
- **Forestry.StanForD.Harvesting gets a hook, not the rules**: an abstract `MetricIdentification` (the stem's `Id`, a
  log's `Id`), with StanForD's, `{MachineKey}_{StemKey}`, as the default and the only one it ships. Its policy is
  renamed `MetricIdentificationPolicy`: only a metric has an `Id`. It is thin and runs last, after the dimension and
  document policies, so an identification sees every member (regrouped 2026-12-13, below). Forestry AI's and papiNet's
  `MetricIdentification` are in Forestry.ADX.StanForD, next to their upload rules; Forestry.StanForD stays a
  reflection of the standard.
- **Regrouped: the identification region is StanForD's** (developer, 2026-12-13): `Stem` declares only `MachineKey` and
  `StemKey` in its identification region, `Log` `MachineKey`, `StemKey` and `LogKey`, as the standard identifies them;
  `OperationalContractNumber`, `MachineUserID` and `MachineOwnerID` are dimensions, which another interpretation may
  build its `Id` from. The checks of definitions and the setting of the contract, user id and machine key moved from
  the identification policy to the dimension policies; the identification policy only sets `Id`, last. Declaration
  order is column order, so `Harvesting.kql`'s tables were reordered; ADX maps JSON by name, so tables already created
  keep working, and redeploying the `.kql` keeps them alike.
- **Changes StanForD spec 003**: there, `Id` is StanForD's keys and nothing else. It stays so by default; another `Id`
  is now the choice of an identification set by the bridge.
- **Why one setting**: set apart, the two could disagree, e.g. StanForD's `Id` stored while copies are decided by
  Forestry AI's rule, and a stem's `Id` would then not say which stems the upload took as the same.
- **Alternatives**: the rules in Forestry.StanForD.Harvesting (Forestry AI's rule and the fingerprint, a storage
  concern, in the package that reflects the standard); a package of their own (worth it only with a second user of
  the rules, e.g. Parquet without ADX); Forestry.ADX.PapiNet for papiNet's rule (papiNet's is a view of StanForD
  stems, use case 05, so it reads Harvesting members; a Forestry.ADX.PapiNet would be for papiNet's own messages, later).

## Later: tracing a telemetry to its document (not identification)

The developer (2026-12-11): keeping failed documents, or knowing which document a telemetry came from. That is tracing,
not identification: it says where a stem came from, not whether it is a copy. An upload takes a `Stream` or a
`PipeReader`, so Forestry.ADX knows no file name (spec 001). A caller-given source (a file name, an event id) in the
upload's options could go into blob metadata, into the manifest beside each key's first fingerprint (the practice
keeps the document each stem key first came in, StanForD spec 003 R38), and a copy of a failed document could be
written as blocks while it is read and committed only on failure, keeping memory bounded. The manifest's version
(R4) leaves room for it. A separate board item.
