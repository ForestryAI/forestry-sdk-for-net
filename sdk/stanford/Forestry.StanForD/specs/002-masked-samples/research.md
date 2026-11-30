# Research: Masked StanForD samples

Decisions for StanForD spec 002 (#155), numbered on from spec 001's R1-R9. Each: decision,
rationale, alternatives. Facts checked on 2026-11-29 against the staging folder (structure only, no
values copied) are marked **Checked**.

## R10 - The samples' projects and layout

- **Decision**:

  ```text
  samples/
  ├── README.md                                  why samples exist (FR-001)
  ├── Directory.Build.props                      imports the root props; not shipping
  └── stanford/
      ├── README.md                              StanForD, the messages, masking and trimming
      ├── Forestry.Samples.StanForD.slnx         the samples' one solution (CI, R18)
      ├── documents/<masked contract>/{harvesting, forwarding, harvesting-quality}/
      ├── masking/
      │   ├── src/Forestry.Samples.StanForD.Masking.csproj      console tool
      │   ├── src/rules.json                     element rules (names only, no data, R12)
      │   └── test/Forestry.Samples.StanForD.Masking.Tests.csproj
      └── harvesting/
          ├── src/Forestry.Samples.StanForD.Harvesting.csproj   console sample
          └── test/Forestry.Samples.StanForD.Harvesting.Tests.csproj
  ```

  `forwarding/` and `harvesting-quality/` samples come later (spec: not here).
- **Checked**: the repository's common build settings apply to projects named `Forestry.*`
  (`ProjectStartsWithStandardName` in the root `Directory.Build.props`); XML docs are required only
  for shipping libraries, so sample code needs none.
- **Rationale**: FR-001, FR-002; sample projects are named and built like the packages, never packed.
- **Alternatives considered**: samples under `sdk/stanford/` (they would look like packages); one
  project for tool and sample (two different jobs).

## R11 - The mapping and deny list, in the staging folder

- **Decision** (developer, at the plan review: private, and beside the files it maps):
  `<staging>/mapping.json`, at the top of the staging folder, beside the contract folders, outside the
  repository. It is not keyed by file: it maps **real values to their masks, by kind** (a contract
  number to its 8-digit identity, an operator's name to `Operator 3`, a machine key to its new GUID, a
  file name to its masked name …), and per forest object its coordinate transform (R14). One mapping
  for all contracts, so an operator or business met in two contracts gets the same label in both.
  Masking reads it first and adds to it:
  - the same staging documents masked again with the same mapping give the very same masked files
    (FR-013);
  - a new document of an already masked contract reuses its masks (FR-012).
  - The deny list is the mapping's real side (every value masked), plus the real file and folder names:
    nothing to keep in sync by hand (FR-016).
  The developer keeps it private and backs it up with the staging folder.
- **Rationale**: one file holds everything that must not be lost or committed; the deny list cannot
  miss a value that was masked.
- **Alternatives considered**: a keyed hash (HMAC) instead of a mapping (consistent without a file, but
  numbered labels and Raindrop contract numbers need state anyway); a deny list kept by hand (misses
  values).

## R11a - No recursive search for files

- **Decision** (developer, at the plan review: recursion postponed): every folder is read at a fixed
  depth, never searched recursively:
  - the masking tool reads `<staging>/<contract>/<message>/*` only: the contract folders named on its
    command line, and in each only `harvesting`, `forwarding` and `harvesting-quality`, with the files
    directly in them; anything deeper is ignored, and a file of the wrong message in a folder is
    reported, not masked;
  - `RealDocuments` and the Harvesting sample read `samples/stanford/documents/<contract>/harvesting/*`;
    with `STANFORD_HPR_FOLDER` set, that one folder's files, as today.
- **Rationale**: the layout is fixed and known; searching down a tree can pick up files nobody meant.
- **Alternatives considered**: recursive search from a folder (later, if a layout needs it).

## R12 - Element rules: kept, masked, removed

- **Decision**: `masking/src/rules.json` (committed: element names only) lists every element and
  attribute the tool may meet, each with one rule:
  - `keep`: copied as it is (measurements, keys, species, products, prices, dates and times, FR-011);
  - `remove`: dropped with its children (Sender's `Extension`, FR-010; the five trimmed definitions,
    R22);
  - a masking kind (R13): `contract`, `label:<Kind>`, `code`, `guid`, `email`, `phone`, `latitude`,
    `longitude`, `altitude`, `session`.
  Rules match an element by its name, or by `parent/name` where a name means different things under
  different parents. An element or attribute without a rule refuses the whole document, naming it and
  its path (FR-014, clarification 3).
- **Checked**: the three messages' roots are `HarvestedProduction`, `ForwardedProduction` and
  `HarvestingQualityControl` (the last without the namespace declaration first); Sender's `Extension`
  holds machine-specific `var…` elements.
- **Rationale**: an allow-list in one reviewable file; adding a rule is a one-line change.
- **Alternatives considered**: rules in code (harder to review); XPath rules (more than names need).

## R13 - Masking kinds

- **Decision**:

  | Kind | Masked to | Elements (FR) |
  |---|---|---|
  | `contract` | an 8-digit Forestry.Raindrop identity, Digits alphabet, no prefix or separator, epoch an hour before the run, 12 hours, 1,000 per second (FR-004, FR-021) | `ContractNumber` |
  | `label:<Kind>` | `<Kind> <n>`, numbered in order first met (clarification 2): `Object 1`, `Operator 3`, `Business 2`, `Delivery 4`, `Location 1`, `Measurer 1`, `Street 1`, `City 1` … | names, business names, team, district, forest owner, auditing organisation, addresses, location and delivery names (FR-005, FR-006, FR-008) |
  | `code` | the same shape: each digit a random digit, each letter a random letter, other characters kept (`op-0002`, `CAL-55021`, plain digits) | user ids, business ids, real-estate ids, machine owner and user ids, caliper and head ids (FR-005 to FR-007) |
  | `guid` | a new random GUID | `MachineKey`, session ids (FR-007, FR-008) |
  | `email` | `<label>@example.com` | `Email` |
  | `phone` | a number in the range Sweden reserves for fiction (070-174 06 05 to 070-174 06 99) | `Phone`, `Fax` |
  | `latitude`, `longitude`, `altitude` | moved per forest object (R14) | coordinates (FR-009) |

  Each mask is recorded in the mapping (R11) and reused for the same real value everywhere (FR-012).
  Free text that is neither a name nor a code (e.g. comments) is `remove` unless reviewed as safe.
- **Rationale**: FR-004 to FR-012; masks keep their kind and are obviously masked.
- **Alternatives considered**: realistic fake names (clarification 2 chose labels); hashing digits
  (not shorter or safer than a recorded random value).

## R14 - Moving the geography

- **Decision**: per forest object (a contract's object, by its real identity): the first stem
  coordinate met is its pivot; a coordinate is turned into metres east and north of the pivot (a local
  flat projection, exact enough over a harvest's few kilometres), rotated by the object's angle, and
  placed around the object's target point; altitude is shifted by the object's offset. Angle, target
  and altitude offset are random per object and recorded in the mapping. Targets lie in the open North
  Atlantic (about 45-55°N, 20-35°W), each object at its own point: the stems keep their pattern, but on
  a map they lie on open water, on no land and so on nobody's forest (developer's question at the plan
  review, answered: yes, into the ocean). Coordinates keep their number of decimals. Forwarding's location coordinates use the
  document's object.
- **Checked**: coordinates are WGS84 decimal degrees (`Latitude`, `Longitude`, `Altitude` under
  `StemCoordinates` and `LocationCoordinates`); 285 of 287 documents sampled define one object, 2 define
  two.
- **Rationale**: clarification 1 (shifted and rotated, distances true); on the ocean nobody's land can
  be recognised.
- **Alternatives considered**: a shift on land (could fall on someone's forest); a global rotation
  (one object's transform would reveal the others').

## R15 - Writing a masked document

- **Decision**: `System.Xml.Linq` (`XDocument.Load` with `LoadOptions.PreserveWhitespace`, saved
  without reformatting), so the masked document reads like the original (FR-011). File names become
  `<yyyy-MM-dd-HHmm>.<hpr|fpr|hqc>.gz` from the document's creation time (`-2`, `-3` on a clash);
  folders the masked contract number; the plain XML for each message and contract is its smallest
  document, written once more unzipped (`--plain none` leaves it out). Smallest, not earliest: the first
  real run's earliest Harvesting document was 3.2 MB, too big to read in a browser; the smallest shows
  the same structure in kilobytes (developer, 2026-11-30). Only the plain XML is committed;
  `samples/stanford/documents/**/*.gz` is ignored by git, so whole contracts stay local (2026-11-30). A document that fails to load or meets an element without a rule
  is reported and skipped, its contract's samples left unchanged.
- **Rationale**: the tool is a sample, not shipped: `System.Xml.Linq` is simplest and keeps formatting;
  Forestry.Xml only reads.
- **Alternatives considered**: Forestry.Xml with a writer (none exists); `XmlReader`/`XmlWriter`
  streaming (more code for documents of about 1 MB).

## R16 - The deny-list test

- **Decision**: in the masking tests, `[DenyListFact]` (skipped unless `STANFORD_STAGING_FOLDER` names the
  staging folder): reads `<staging>/mapping.json`'s real values (R11) of at least 6 characters, or 6 digits, and checks
  every file under `samples/stanford/documents/`, unzipped, and every file and folder name, case
  insensitively; a failure names the file and the value's kind, never the value (FR-016, SC-001).
- **Rationale**: S1; the test runs where the real values are, the developer's machine, before a commit.
- **Alternatives considered**: running it in CI (the real values must not leave the machine).

## R17 - Tests of the masking itself

- **Decision**: unit tests over handwritten fragments in `masking/test/Fragments/` (no real data):
  every kind masks and keeps its kind; kept values are equal; the same value masks the same in two
  documents; a rerun with the mapping gives the same bytes; an element without a rule refuses the
  document, naming it; distances between masked stems equal the originals' to within 0.5 m; `Extension`
  is removed.
- **Rationale**: C6 (test shells before code); A4 (fragments).

## R18 - RealDocuments and CI

- **Decision**: `RealDocuments` (Forestry.StanForD tests) reads `STANFORD_HPR_FOLDER` when it is set,
  as today; otherwise the repository's `samples/stanford/documents/*/harvesting/` folders, found by
  walking up from the test assembly to the folder holding `samples/` (FR-018). `[RealDocumentFact]` skips
  only when neither has documents. CI: a `build-test` entry for `samples/stanford/Forestry.Samples.StanForD.slnx`
  in `ci.yml` (eng A0); the Harvesting sample runs inside its tests with a small cap (FR-020).
- **Rationale**: US2; the existing phase, no new workflow.
- **Alternatives considered**: a separate workflow for samples (eng P10 keeps phases shared).

## R19 - The Harvesting sample

- **Decision**: `dotnet run -- [--cap <n>] [--contract <masked number>] [--output <folder>]`, default cap
  10,000 telemetries, default output `out/` beside it (git-ignored). It deserializes each masked Harvesting
  document with `new DeserializeXmlOptions().AddHarvesting()`, keeps a stem's logs until the stem itself
  completes (logs complete before their stem), and writes the stem and its logs together only when they
  fit under the cap; then it stops, printing stems, logs and files (FR-019).
- **Rationale**: a whole stem or nothing: the cap never splits one (US3-2).
- **Alternatives considered**: a cap on stems only (log counts vary a lot per stem).

## R20 - Forestry.Raindrop from nuget.org

- **Decision**: the masking tool references `Forestry.Raindrop` `1.0.0-rc.1` by `PackageReference`,
  versioned in `eng/packaging/Directory.Packages.props`; the Harvesting sample references the StanForD
  and JsonLines projects (unreleased).
- **Rationale**: FR-021 (the published package in real use, #161).
- **Alternatives considered**: a project reference (always the latest code, not what users get).

## R21 - Which contracts

- **Decision**: the developer chooses two contracts in the staging folder covering the three messages
  (the spec's assumption); they are named on the tool's command line only, never in the repository.
- **Rationale**: S1; the developer's data choice (C7).

## R22 - Trimming

- **Decision** (developer, 2026-11-29): `remove` rules in `rules.json` for `SpeciesGroupDefinition/Grades`, `SpeciesGroupDefinition/ButtEndProfileExtrapolation`, `ClassifiedProductDefinition/DiameterDefinition`, `ClassifiedProductDefinition/LengthDefinition` and `ClassifiedProductDefinition/ProductMatrixes`, each noted
  "trimmed: unrelated to stem and log telemetries". Removing an element with its children is
  `XElement.Remove()` (R15). Done in the first masking run.
- **Checked**: Forestry.StanForD's code reads none of them; in the largest staging document they are
  about 2% of its size (Sender's `Extension` about 9%); `Grades`, `DiameterDefinition`,
  `LengthDefinition` and `ProductMatrixes` are required by the V4p1 schema, `ButtEndProfileExtrapolation`
  is optional.
- **Rationale**: samples that hold what the SDK uses are easier to read; the SDK does not validate
  documents, so the tests and the Harvesting sample work on trimmed ones.
- **Alternatives considered**: trimming only optional elements (the developer chose all five).
