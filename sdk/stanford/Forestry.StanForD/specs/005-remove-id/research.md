# Research: metrics without an `Id`

Decisions continue the silo's numbering (R53 was spec 004's last). All agreed by the developer, 2026-12-29 (C7).

| # | Decision | Status |
|---|---|---|
| R54 | `Id` goes without a replacement; `Metric` stays, empty | P1, agreed 2026-12-29 |
| R55 | `Identification` goes; Forestry.ADX.StanForD gets a delimiter of its own | P2, agreed 2026-12-29 |
| R56 | A baseline proves that nothing else changes | Agreed 2026-12-29 |
| R57 | Choosing an interpretation sets only the writing side | Agreed 2026-12-29 |
| R58 | Users of `Id` change first, `Id` goes last | Agreed 2026-12-29 |
| R59 | Examples name the members, and which ones | Agreed 2026-12-29 |
| R60 | What happens to the tests | Agreed 2026-12-29 |
| R61 | Four packages change together, and wait for one release after ADX has moved | Agreed 2026-12-29 |
| R62 | No run against real Azure in this spec | Agreed 2026-12-29 |

## The layer underneath

`Id` is built while reading, from members that are on the metric already. Writing never looks at it: it asks the
interpretation for the same members a second time.

```text
today
                     ┌─ reading ──────────────────────────────┐   ┌─ writing ─────────────────────────────┐
document ──▶ members ─┬─────────────────────────────────────────▶ interpretation ──▶ manifest: new or duplicate
                      └─▶ MetricIdentification ──▶ Id ──────────▶ a column nobody asks for
                              ▲                                        ▲
                              └────── must be the same choice ─────────┘

after
document ──▶ members ───────────────────────────────────────────▶ interpretation ──▶ manifest: new or duplicate
```

### One stem, followed by hand

| | Today | After |
|---|---|---|
| Members | `MachineUserID` 14136, `OperationalContractNumber` 03687424, `StemKey` 139323, `StemNumber` 15, `DBH` 322, `ButtLogLength` 430 | the same |
| `Id` | `14136_03687424_139323` | gone |
| Manifest | contract 03687424 and machine 14136 | the same |
| Entry in it | stem 139323, with the fingerprint `15:322:430` | the same |

## R54 - `Id` goes, `Metric` stays

- **Decision**: `Metric` loses its only member and stays as an abstract class. `Stem`, `Log`, `PartialLoad` and
  `ObjectEnd` still extend it.
- **Rationale**: it says which telemetries are written, which the context-only ones are not. Reading needs nothing from
  it: Forestry.Serialization creates metrics by their type.
- **A gain**: `Id` is `required`, so everyone creating a metric in a test must write `Id = string.Empty`. That goes too.
- **A document without a machine key still fails**: `StanForDContext.MachineKey` does that, before `Id` is built, in
  both packages. The message says that the metric "cannot be identified", which is still true.

## R55 - `Identification` goes

- **Decision**: `Identification.Create` and `Identification.Delimiter` are removed. Forestry.ADX.StanForD joins a load
  key and a partial load key with the same `_`, from a private constant.
- **Rationale**: `Create` only builds `Id`s. The delimiter is what a manifest's entries are written with, so it belongs
  to the writing side and must not change (FR-009).

## R56 - A baseline proves that nothing else changes

- **Decision**: [baseline.cs](baseline.cs) reads all 463 masked documents and prints a hash over every member of every
  metric except `Id`, and one over what each interpretation takes each metric for: scope, key, fingerprint. The same
  hashes before and after show SC-001 and SC-002. It names neither `Id`'s builders nor `Identification`, so it compiles
  on both sides.
- **Measured 2026-12-29**, before the change, on `896af86`; two runs gave the same hashes:

| | Harvesting | Forwarding |
|---|---|---|
| Documents | 246 | 217 |
| Metrics | 90,374 stems, 246,544 logs | 5,755 partial loads, 5 object ends |
| Members except `Id` | `1d7c32526418d398` | `e97edd89ed370be0` |
| Forestry AI | `c9b32e3af16d4af9` | `f2a47f4c762aef14` |
| papiNet | `cb7e98488759609c` | none |
| StanForD | `34a18e8dd5cc23d7` | `74e292b77fedc4d1` |
| Time per metric, median | 88 and 94 µs | 3,046 and 3,008 µs |

- **Measured again 2026-12-29, after the change**: the same counts and the same seven hashes. The median time per metric
  was 47 µs for Harvesting and 1,366 µs for Forwarding. That is not slower (SC-005), but it is not proof of anything
  faster either: the first measurement may have shared the computer with other work.
- **Its limits**: most of the documents are only on the developer's computer, since 14 of them are committed. CI
  therefore relies on the tests. The time is this computer's, and Forwarding's is high because a document has few metrics
  and many definitions.
- **The upload itself** is covered by the existing tests over a stand-in for Blob Storage, which count what is stored.

## R57 - Choosing an interpretation sets only the writing side

- **Decision**: `UseIdentification` only sets `UploadOptions.CreateIdentification`. The property `MetricIdentification`
  goes from `HarvestingIdentification` and `ForwardingIdentification`.
- **Rationale**: today it also replaces `CreateDeserializeOptions`, to make the `Id` agree. **Confirmed by running it**
  (2026-12-29): a user's own factory, set first to ignore unmatched measurements, is not called after
  `UseIdentification`. Nothing says so. With no reading side there is nothing to replace, so FR-010 follows without
  new code.
- **The default** stays where it is: `CreateOptions` chooses Forestry AI's.

## R58 - Users of `Id` change first

- **Decision**: Forestry.ADX.StanForD, the Kusto scripts, the samples and the READMEs stop using `Id` while it still
  exists. Then it is removed from the StanForD packages.
- **Rationale**: the packages reference each other as projects, so removing it first breaks all of them at once. This
  way every step builds and is tested.
- **In between**, stored files hold StanForD's `Id` whichever interpretation is chosen. Nothing reads it, and nothing is
  released before the end.

## R59 - Examples name the members

- **Decision**: the examples that remove duplicates name these members:

| Example | Members |
|---|---|
| Forwarding sample and README, partial loads | `MachineKey`, `LoadKey`, `PartialLoadKey` |
| Forwarding sample and README, object ends | `MachineKey`, `ObjectKey`, `OperationalContractNumber` |
| Forestry.ADX's README, stems | `Contract`, `MachineUserID`, `StemKey` |
| Kusto functions | unchanged: they already name theirs |

- **Rationale**: the samples keep today's members, so they print the same figures (SC-003). Only the sentence "remove
  copies by Id" changes, to name them. Forestry.ADX's README follows the default interpretation.
- **Stored files**: an external table reads JSON by column name, so a table without `Id` ignores it in older files. This
  is how ADX is documented to work; it is checked on a cluster later (R62).
- **Found on the way**: the silo's ARCHITECTURE.md still describes an `Id` from before spec 003, with the contract number
  and `-`. FR-013 replaces it.

## R60 - What happens to the tests

- **Decision**:

| Tests today | After |
|---|---|
| `IdentificationCreateTests`; the `Id` test in `MetricTests`; the ones replacing `MetricIdentification` | Removed with what they test |
| Harvesting's and Forwarding's `IdentificationTests` | Kept, comparing the members instead of the text. That a missing machine key, machine user id or definition fails is not touched |
| Harvesting's `InterpretationTests` | Kept: they already compare members. They count against StanForD's members instead of distinct `Id`s |
| Forestry.ADX.StanForD's tests | Compare members instead of `Id`; the manifests' expected contents do not change |
| `KustoTests`, `ForwardingKustoTests` | Count distinct members instead of distinct `Id`s |
| Lists of public types | Lose `Identification` and `MetricIdentification` |

- **New tests**, as shells before the code (C6): no metric has an `Id`; `UseIdentification` keeps the user's reading
  options, in both messages; Forwarding's members build both its interpretations, as Harvesting's test does.

## R61 - Four packages change together, and are released later

- **Decision**: Forestry.StanForD becomes rc.3, Forestry.StanForD.Harvesting rc.3, Forestry.StanForD.Forwarding rc.2
  and Forestry.ADX.StanForD rc.5, with `(Unreleased)` in their change logs. **None is released after this spec.** They
  wait until ADX has moved onto the generic resource logic, and are released together with that (developer, 2026-12-29).
- **Rationale**: a release takes three rounds (StanForD, then Harvesting and Forwarding, then ADX.StanForD), since each
  package needs its dependencies on nuget.org first, and nuget.org can take over an hour each time. The resource options
  and new names that follow are breaking too, so users upgrade once instead of twice. Development does not wait: the
  packages reference each other as projects.
- **The cost**: if one of the four needs a fix before then, it is released with these changes in it, or from a branch of
  its last release.
- **The pack** compares each package with its last release and fails on what is removed. The releases compared with were
  built from their tags, not downloaded; CI compares with the published ones. Each of the four gets a
  `CompatibilitySuppressions.xml`, reviewed in the pull request, and deleted after the release (`doc/dev/Pipelines.md`).
- **The four must be upgraded together**: Forestry.ADX.StanForD rc.4 calls `MetricIdentification`, so with the new
  StanForD packages it fails while running. The change logs say so.
- **Forestry.ADX** gets only documentation here, so its version does not change.

## R62 - No run against real Azure

- **Decision**: nothing in this spec is run against real Azure (developer, 2026-12-29, for cost and time). One run is
  saved for when ADX moves onto the generic logic, before its release. It then also runs the Kusto scripts without `Id`.
- **Rationale**: how blobs and manifests are written does not change here; a stored line only loses one value. The tests
  over a stand-in for Blob Storage and the baseline (R56) cover that. Later, the code that talks to Azure moves, which the
  stand-in cannot fully vouch for, above all leases.
