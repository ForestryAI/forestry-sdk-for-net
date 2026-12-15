# Implementation Plan: Uploads of one scope wait in order

**Branch**: `adx-004-manifest-waiting` | **Date**: 2026-12-14 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/004-manifest-waiting/spec.md`

**Status**: Draft, for the developer's review

## Summary

The client lines up its own uploads per manifest name: only the first in line leases the manifest, the others wait
without calling Blob Storage, and each gets its turn in the order it asked (R1). `MaxManifestWait` covers the line and
the lease together (R2). Between processes, lease retries are spread at random (R3), and the README says a pipeline
keeps one scope on one consumer (R4). `UploadResult.Timings` splits an upload's time into phases (R5).

A new sample measures how often machines send documents, from the masked samples' creation times, and keeps the
tables in three READMEs true by a test (R6). The samples order documents by creation time, which also fixes a name
sort that put a minute's second document first (R7).

## Technical Context

**Language/Version**: C# on .NET 10 (`$(RequiredTargetFrameworks)`)

**Primary Dependencies**: unchanged (A1); the transfers sample references Forestry.Xml

**Storage**: no new Blob Storage call

**Testing**: xUnit; the fake Blob Storage and fake clock (spec 003), a fixed random source; the masked samples

**Target Platform**: any .NET 10 host

**Project Type**: Forestry.ADX, the upload sample, a new transfers sample, READMEs of the samples, Forestry.ADX,
Forestry.StanForD and Forestry.StanForD.Harvesting

**Performance Goals**: no extra Blob Storage call per upload; waiters in line make none (R1)

**Constraints**: memory per idle client constant (SC-006, FR-004); commit, save, release (R7 of spec 003)

**Scale/Scope**: about 250 lines of source in Forestry.ADX, 400 in the samples, 600 of tests

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Built on the SDK's own pieces | The client's `TimeProvider`; the transfers sample reads with Forestry.Xml | Pass | Pass |
| C1 Blob Storage only | No new call | Pass | Pass |
| C2 Layout is ADX's design | Unchanged | Pass | Pass |
| C3 Bounded memory | A line exists only while an upload waits or holds (FR-004); timings are eight durations | Pass | Pass |
| C4 Portable concepts | Counterparts in the data model | Pass | Pass |
| C5 Test-first | Shells per story, reviewed before code | Pass | Pass |
| C6 Design ownership | R1-R8 agreed with the developer 2026-12-15 (R2, R5 names, R6 time of day and R7 revised) | Pass | Pass |
| D0 Public documentation | XML docs on `UploadTimings`; README sections "Uploads at the same time" and the timings; examples are tests | Pass | Pass |
| S0 Credentials out of sight | Timings hold durations only | Pass | Pass |
| A1 References | No new package reference in the libraries | Pass | Pass |
| A3 Tests | Fake storage, fake clock, fixed random, no sleeps | Pass | Pass |
| A4 Masked samples only | The measurement reads the masked samples; its tables show counts and times, no identifiers | Pass | Pass |

## Project Structure

### Documentation (this feature)

```text
specs/004-manifest-waiting/
├── spec.md
├── plan.md              # this file
├── research.md          # R1-R8
├── data-model.md
├── quickstart.md
├── contracts/
│   └── public-api.md
└── tasks.md             # next
```

### Source Code

```text
sdk/azure/Forestry.ADX/
├── src/ManifestQueue.cs               # internal: a line per manifest name (new)
├── src/ManifestLeases.cs              # turn, then lease; equal jitter; turn handed over after release
├── src/AzureDataExplorerClient.cs     # owns the queue; measures the phases
├── src/AzureDataExplorerClientOptions.cs # internal Random beside TimeProvider
├── src/UploadResult.cs                # Timings, UploadTimings
├── test/ManifestQueueTests.cs         # US1 (new)
├── test/LeaseTests.cs                 # US2 jitter
├── test/TimingTests.cs                # US5 (new)
└── README.md                          # Uploads at the same time; timings

samples/stanford/
├── shared/DocumentHeader.cs           # creation time, contract, machine user id (new, linked into the samples)
├── harvesting/src/HarvestingDocuments.cs # orders by creation time
├── upload/src/UploadSample.cs         # --parallel; prints timings
├── transfers/src, transfers/test      # the measurement and its README test (new)
└── README.md                          # How often machines send documents

sdk/stanford/Forestry.StanForD.Harvesting/README.md # the Harvesting table
sdk/stanford/Forestry.StanForD/README.md            # the Forwarding and Harvesting quality tables
```

**Structure Decision**: the waiting in Forestry.ADX, where the leases are; the measurement in the samples, since it
reads documents, not uploads, and covers a message without a package yet.

## Spec changes with this plan

- **FR-012**: the time per phase is `UploadResult.Timings` (R5).
- **US4**: the upload sample gains `--parallel` for quickstart's step 1 (R7).

## Complexity Tracking

None: no rule needs an exception.
