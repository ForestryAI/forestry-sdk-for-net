# Forestry Raindrop Constitution

Rules no design decision may override, for the Raindrop silo (Forestry.Raindrop) only. Each rule
names the spec-kit area it covers (Architecture, Code quality, Security, Documentation, Workflow).
Terms are defined under Definitions. Agreed by the developer in #159 (2026-11-29).

**Scope**: the package `Forestry.Raindrop` in `sdk/raindrop/Forestry.Raindrop/` and its tests:
structured identities, their options, factories, alphabets and text. Out of scope: where node ids
come from in a given host (examples only, e.g. Service Fabric); storing or registering identities;
SDK engineering (governed by `eng/`).

## Core Principles

### C0. Unique without external resources

- **Covers**: Architecture
- **Rule**: Identities from factories with the same options MUST be unique across the lifetime,
  creation rate and nodes those options allow, without any network call, store or lock outside the
  process.
- **Rationale**: Raindrop's reason to exist: unique identities on many nodes with nothing to ask.
- **Checked by**: Tests per alphabet creating identities at the creation rate, on several nodes, and
  finding no duplicate.

### C1. Ordered by time

- **Covers**: Architecture
- **Rule**: Identities from one factory MUST sort by their creation time, both as values and as
  text in their alphabet.
- **Rationale**: Time-ordered identities index and partition well, and say when they were made.
- **Checked by**: Tests per alphabet comparing creation order with value and text order.

### C2. Options decide, the layout follows

- **Covers**: Architecture
- **Rule**: What a developer chooses (prefix, alphabet, length, lifetime, creation rate, nodes,
  separator) MUST be options; the bits and masks computed from them are internal. Options that cannot
  hold their lifetime, creation rate and nodes in their length and alphabet MUST fail when they lock,
  naming what does not fit, never truncate or wrap.
- **Rationale**: A developer reasons about lifetime and throughput, not bit masks; a layout that
  silently wraps produces duplicates later.
- **Checked by**: Tests for options that fit and options that do not, per alphabet.

### C3. One alphabet per identity

- **Covers**: Architecture
- **Rule**: Every identity's text MUST use the one alphabet its options name, and MUST read back to an
  equal identity. Crockford base 32 is the default.
- **Rationale**: An identity must be recognisable as its kind and survive being written down.
- **Checked by**: Round-trip tests per alphabet, including the longest and shortest identities.

### C4. Cheap identities

- **Covers**: Code quality
- **Rule**: An identity MUST be a value type; creating one allocates at most its text, and comparing
  two allocates nothing.
- **Rationale**: Identities are created at high rates on every node; the README promises they cost
  very little memory or CPU.
- **Checked by**: Performance tests (trait `Category=Performance`) measuring allocations and time per
  identity.

### C5. Test-first

- **Covers**: Code quality
- **Rule**: Each assertion row MUST get a test shell before code is written. The developer reviews
  the shells in a test review task before any code.
- **Rationale**: Same as the other silos.
- **Checked by**: Every assertion row maps to a test; the review task is closed before coding.

### C6. Design ownership

- **Covers**: Workflow
- **Rule**: The developer owns the constitution and every spec-kit input. AI decisions are proposals
  until the developer confirms them.
- **Rationale**: Same as the other silos.
- **Checked by**: Confirmed decisions; review tasks closed by the developer.

### D0. Public documentation

- **Covers**: Documentation
- **Rule**: XML doc comments on every public member; the README explains what an identity is made of,
  how to choose its options, what identities look like in each alphabet, and why (e.g. why Crockford).
- **Rationale**: The package is public on GitHub, and an identity scheme is only trusted when its
  reasons are visible.
- **Checked by**: The build warns on missing XML docs; the README matches the code.

### S0. No silent duplicates

- **Covers**: Security
- **Rule**: A factory MUST NOT hand out an identity it may already have handed out: when the creation
  rate is exceeded it waits for the next time step, and when the clock goes backwards it does not
  reuse a time step.
- **Rationale**: A duplicate identity is invisible until two things collide in storage.
- **Checked by**: Tests with a replaced clock exceeding the rate and going backwards.

## Additional Constraints

- **A0** (Code quality): Targets the SDK's supported target frameworks, as defined in the engineering
  constitution (`eng/.specify/memory/constitution.md`, Definitions).
- **A1** (Architecture): References no other SDK package and no third-party NuGet package; options are
  plain classes that Microsoft.Extensions.Options can bind, without Raindrop depending on it (its tests
  may).
- **A2** (Workflow): Builds follow the SDK's shared engineering (`Directory.Build.props`, `eng/`,
  `doc/dev/`), referenced, not copied.
- **A3** (Code quality): Every test labels its steps `// Arrange`, `// Act`, `// Assert`. Slow tests
  carry the trait `Category=Performance`, are left out of the default run by the test project's
  `.runsettings`, and gate the end of every user story.

## Definitions

- **Identity**: A structured value made of a prefix and a suffix; the suffix packs a time, a creation
  sequence and a node.
- **Options**: What a developer chooses for a kind of identity: prefix, alphabet, suffix length,
  lifetime, creation rate, nodes and separator.
- **Factory**: Creates identities from one set of options on one node.
- **Layout**: The bits and masks for time, creation sequence and node, computed from the options.
- **Alphabet**: The characters an identity's suffix is written in, e.g. Crockford base 32, the full
  alphabet, digits only or letters only.
- **Lifetime**: How long a factory's time component lasts before identities could repeat.
- **Creation rate**: How many identities one node can create per time step.
- **Node**: One running instance creating identities, told apart by its node id.

## Governance

- **G0** (Workflow): The spec-kit markdown is the source of truth and MUST NOT diverge from the code.
  Board features, tasks and bugs are motivators for moving forward: they may diverge from the truth,
  the spec-kit markdown may not.
- **G1** (Workflow): Changing a principle is a deliberate amendment (versioned, dated, with a reason).
  Versions follow MAJOR (principle removed or redefined), MINOR (principle or section added), PATCH
  (wording only). A version takes effect when merged to `main`.
- **G2** (Workflow): Until a working `1.0.0-beta` exists, the developer is the only contributor.

## Amendments

- **1.0.1** (2026-11-29, agreed by the developer in #159, takes effect on merge to `main`). Reason:
  the type that creates identities is named `IdentityFactory` (developer). Wording only (PATCH):
  "generator" -> "factory" in the Scope, C0, C1, S0 and Definitions (Generator renamed Factory).

- **1.0.0** (2026-11-29, agreed by the developer in #159, takes effect on merge to `main`). First
  version, drafted by Claude for the rework of #159.

**Version**: 1.0.1 | **Ratified**: 2026-11-29 | **Last Amended**: 2026-11-29
