# Feature Specification: Each stem and log once

**Feature Branch**: `adx-002-unique-stems`

**Created**: 2026-12-04

**Status**: Implemented (2026-12-11; agreed by the developer 2026-12-04, including the check without position and constitution 1.2.0)

**Input**: The developer (2026-12-04): handle duplicates and the identification of stems and logs before joining small
blobs and Parquet. Forestry.ADX.StanForD identifies a stem by machine user id, contract number and stem key, with
position, diameter and log lengths as a check (#189).

## Driving needs

- **Counts must be right**: harvesters send stems again in later documents and every copy is stored. 20 masked documents
  of one contract hold 54,684 stems, of which 6,024 are different.
- **A wiped computer**: the machine may start its stem keys again. Two different stems then have the same `Id`, and
  today's functions keep only the later one.

## What exists today

`UniqueStems()` and `UniqueLogs()` in [`Harvesting.kql`](../../../Forestry.ADX.StanForD/kusto/Harvesting.kql) keep the
latest copy of each `Id` (contract, machine user id, stem key and, for logs, log key). They cannot tell a repeated stem
from a reused key.

## The check: values already uploaded, not position

#189 planned to check the position, which needs the crane tip read and uploaded. The masked samples (35,605 different
stems, 6,108 of them repeated) suggest a simpler check:

| Value | Differs between copies of a stem |
|---|---|
| Stem number, diameter (DBH), species group | never |
| Log length, log diameters | never |
| Log volumes | in 6,006 stems |
| Position | in 6,008 stems (up to 1.2 m, from rounding) |

Position would need a tolerance, which a query cannot group by. The values that never differ can simply be added to what
the functions group by.

To test it, half of each machine's stems were given the other half's keys and stem numbers, as after a wipe:

| Check added to `Id` | Different stems or logs lost |
|---|---|
| Stems: none (today) | 100% |
| Stems: DBH | 0.57% |
| **Stems: DBH and species group** | **0.22%** |
| Logs: none (today) | 100% |
| Logs: length | 2.46% |
| **Logs: length, butt and top diameter** | **0%** |

The stem number is added too. It tells stems apart whenever it was not reset together with the stem key.

**Limits of the evidence**: nearly all repeated stems (6,007) come from one machine, and the wipe is simulated. No sample
is known to come from a wiped computer.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Stems and logs survive a reused key (Priority: P1)

An analyst counts stems and volume in ADX for a contract where the harvester's computer was wiped. Every felled stem and
its logs are counted, each once.

**Why this priority**: Losing felled timber from the counts is worse than any duplicate, because nothing shows it.

**Independent Test**: Group telemetries from a masked document, and a copy of it with stem keys reused, by the columns the
script groups by. No cluster is needed.

**Acceptance Scenarios**:

1. **Given** a stem sent in three documents, **When** `UniqueStems()` is called, **Then** it is returned once, from the
   latest document.
2. **Given** two stems with the same `Id` and different diameters, **When** `UniqueStems()` is called, **Then** both are
   returned.
3. **Given** two logs with the same `Id` and different lengths, **When** `UniqueLogs()` is called, **Then** both are
   returned.

### Edge Cases

- **Two stems with the same `Id`, stem number, diameter and species group**: only the later is kept, though its logs and
  the other's are both counted unless they match too.
- **A stem corrected later** (e.g. another species group): counted twice. The samples have none.
- **Two documents created at the same time**: one copy is kept, either one; the samples' only differences are rounding.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `UniqueStems()` MUST return one stem per contract, `Id`, stem number, DBH and species group key, from the
  latest document.
- **FR-002**: `UniqueLogs()` MUST return one log per contract, `Id`, stem number, length, butt diameter and top diameter
  (over bark), from the latest document.
- **FR-003**: The functions MUST use only columns already uploaded, so stored blobs need not be uploaded again.
- **FR-004**: The README MUST say what makes two copies the same stem or log, and the limits above.

### Out of scope

- Reading the crane tip. It remains useful for maps and can be its own feature.
- Choosing StanForD's own keys instead (#188).
- The manifest (#191), which would stop duplicates from being stored at all.

## Success Criteria *(mandatory)*

- **SC-001**: The 20 documents of masked contract 03687424 still give 6,024 stems and 16,659 logs.
- **SC-002**: In the simulated wipe, at least 99% of the stems and logs whose keys were reused are kept.
- **SC-003**: The manual check on a real cluster (spec 001, T062) gives the counts of SC-001.

## Assumptions

- A machine keeps its machine user id after a wipe, since people set it.
- Scripts defining external tables and functions over the uploaded blobs are in scope (constitution 1.2.0).
