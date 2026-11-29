# Feature Specification: Identity options, alphabets, README and tests

**Feature Branch**: `raindrop-001-identity-options`

**Created**: 2026-11-29

**Status**: Implemented (2026-11-29; US1 #162, US2 #163, US3 #164, US4 #165)

**Input**: User description: "Raindrop spec 001 (#159): options, alphabets (Crockford base 32, full alphabet, digits only, letters only), README and tests. Replace Profile with IdentityOptions (prefix, alphabet, suffix length, lifetime as TimeSpan, creation rate, nodes, separator) locked on first use with the layout internal; an IdentityGenerator per kind of identity replacing the static NewIdentity and its cache, clock replaceable in tests, node id a separate input; bits follow the alphabet; text round-trips; README rewritten including why Crockford; tests per alphabet for uniqueness, time order, round trips and refused options. First real use: digit-only masked contract numbers for #155."

## Driving needs

- **Raindrop in real use** (developer, 2026-11-28): the masked StanForD samples (#155) generate their
  masked contract numbers with Raindrop, digits only, to show the SDK's identity provider at work.
- **Fix before use** (developer, 2026-11-28): the README (17 lines) and the tests are weak, so
  Raindrop is reworked with spec-kit first.
- **Options rather than profiles** (developer, 2026-11-29): what a developer chooses belongs in
  options; what Raindrop computes from them does not.

## What exists today

Found while specifying (code read 2026-11-29), and what this spec changes:

- **A profile mixes choices and layout**: `Profile.Create(prefix, suffixLength, lifetime, creationRate,
  nodes)` takes a lifetime and creation rate as numbers and returns a public record of computed bits
  and masks.
- **A static factory with a hidden cache**: `Identity.NewIdentity(profile)` keeps one factory per
  profile in a static dictionary; the clock cannot be replaced from outside the package.
- **One alphabet**: the suffix is always Crockford base 32 (5 bits per character); the prefix is up to 5
  characters in base 36.
- **Time counted from 1970 and masked**: the time component is the Unix time masked to the timestamp's
  bits, so a lifetime shorter than the time since 1970 wraps around at once and keeps wrapping (an event
  is written when it does). Identities made either side of a wrap do not sort by time, and an identity
  could in principle repeat one from a previous wrap.
- **Text needs a separator to be read**: identities read back only with `-` or whitespace between
  prefix and suffix; an identity written without one, or without a prefix, cannot be read.
- **Seconds or milliseconds**: chosen from the lifetime, creation rate and nodes, seconds preferred.
- **Random filler**: bits left over after time, node and counter are filled at random.

## Clarifications

### Session 2026-11-29

- Q: When options set no epoch, what does Raindrop do? → A: A fixed default (2026-01-01 UTC),
  settable; options whose lifetime has already ended at that epoch are refused when they lock, with a
  message saying to set a later epoch.
- Q: How forgiving is reading Crockford base 32? → A: Crockford only: I and L read as 1, O as 0,
  lower case accepted; U fails with a format error (it is left out against accidental words, looks
  like no digit, and is one of Crockford's check symbols, kept free for one later); no check symbol in
  this spec.
- Q: Which letters does letters only use? → A: All 26 capital letters, as a user would assume from
  "letters"; Crockford base 32 is its own, direct choice, both against visual mistakes and for packing
  into fewer bits to save space (the primary reason when Raindrop was developed).
- Q: Which characters may a prefix use? → A: Today's rule: 0 to 5 base-36 characters (digits and
  A-Z), whatever the suffix's alphabet (the prefix came from Biometria when Raindrop was designed).
  Because the options lock, a reader always knows the prefix and separator, so text without a
  separator still reads back. The prefix and separator come first out of an identity's size, and the
  documentation and refusal messages must say so plainly, e.g. "the prefix is 3 characters plus a
  dash, so the suffix has 4 of the identity's 8 characters".
- Q: Do options set the whole identity's length or the suffix's? → A: The whole identity's length
  (prefix, separator and suffix); the suffix gets what is left after the prefix and separator.
- Naming (developer, after the plan): the type that creates identities is `IdentityFactory`, not
  `IdentityGenerator` as in the input; "factory" throughout.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Choose options and generate identities (Priority: P1)

A developer describes a kind of identity in options (prefix, alphabet, length, how long identities
must stay unique, how many are made per time step, how many nodes make them, and the separator),
creates a factory from those options for the node it runs on, and generates identities. Options that
cannot hold what they ask for are refused with a message saying what does not fit. With no alphabet
chosen, identities are Crockford base 32, as today.

**Why this priority**: Everything else (alphabets, the samples' contract numbers, the README's
examples) is expressed through options and a factory.

**Independent Test**: Create options with Crockford base 32, a factory per node, generate identities
at and beyond the creation rate on several nodes, and check they are unique, ordered by time, the
right length, and read back equal; create options that do not fit and check they are refused.

**Acceptance Scenarios**:

1. **Given** options with the prefix `FOR`, the separator `-`, a length of 12, a lifetime of 17
   years, a creation rate of 32 and 64 nodes, **When** a factory for node 5 generates identities,
   **Then** each is `FOR-` and 8 Crockford characters, unique, ordered by time, and reads back to an equal identity carrying node 5.
2. **Given** options whose lifetime, creation rate and nodes need more bits than their length and
   alphabet hold, **When** the options are used, **Then** they are refused, naming the lifetime, rate
   and nodes asked for and the length that would hold them.
3. **Given** options already used by a factory, **When** a setting is changed, **Then** the change is
   refused: options are locked once used.
4. **Given** a factory whose creation rate is reached within one time step, **When** another identity
   is requested, **Then** it waits for the next time step and the identity is not a duplicate.
5. **Given** a factory with a replaced clock that goes backwards, **When** identities are generated,
   **Then** none repeats and none sorts before an earlier one.
6. **Given** a node id outside the options' nodes, **When** a factory is created for it, **Then** it
   is refused.
7. **Given** a factory whose lifetime has ended (its clock past the options' epoch plus lifetime),
   **When** an identity is requested, **Then** it is refused, never wrapped around.

---

### User Story 2 - Digit-only identities (Priority: P1)

A developer needs identities that look like an existing kind of number, such as a StanForD contract
number: digits only, a chosen length, no prefix and no separator. The masking of #155 generates one per
real contract.

**Why this priority**: It is the first real use, and the reason the alphabets are needed now.

**Independent Test**: Options with digits, no prefix and no separator, length 8; generate identities,
check each is exactly 8 digits, unique, ordered by time, and reads back equal.

**Acceptance Scenarios**:

1. **Given** options with the digits alphabet, no prefix, no separator and a length of 8, **When**
   identities are generated, **Then** each is exactly 8 characters `0`-`9`, unique and ordered by time.
2. **Given** such an identity's text, **When** it is read with the same options, **Then** it gives an
   equal identity.
3. **Given** a lifetime and creation rate that 8 digits cannot hold, **When** the options are used,
   **Then** they are refused, naming the length that would hold them.
4. **Given** text with a character that is not a digit, **When** it is read with digit options,
   **Then** reading fails with a format error naming the character.

---

### User Story 3 - The full alphabet and letters only (Priority: P2)

A developer chooses the full alphabet (all digits and all 26 capital letters), the densest choice when
no person reads the identity, or letters only, for codes that must not look like numbers.

**Why this priority**: Completes the choice of alphabets; no current user needs them yet.

**Independent Test**: The same checks as User Story 1 with each alphabet: uniqueness, time order, length
and round trip; letters-only text has no digit, full-alphabet text may contain I, L, O and U.

**Acceptance Scenarios**:

1. **Given** options with the full alphabet, **When** identities are generated, **Then** they use
   `0`-`9` and `A`-`Z`, are unique, ordered by time and read back equal; the same lifetime and rate fit
   in fewer characters than with Crockford base 32.
2. **Given** options with letters only, **When** identities are generated, **Then** they use `A`-`Z`
   only, are unique, ordered by time and read back equal.
3. **Given** text in one alphabet, **When** it is read with options of another, **Then** reading fails
   with a format error, unless every character belongs to both and it decodes to a valid identity.

---

### User Story 4 - Learn to choose an identity from the README (Priority: P2)

A developer new to Raindrop reads its README and can choose options for their own kind of identity:
what an identity is made of, how lifetime, creation rate, nodes, length and alphabet trade against each
other, what identities look like in each alphabet, why Crockford base 32 is the default, and how a
node's id is found (Service Fabric, and a note on Kubernetes).

**Why this priority**: The package is public; an identity scheme is only trusted when its reasons are
visible (constitution D0). It follows the code it describes.

**Independent Test**: Follow the README alone to create digit-only contract numbers and Crockford
identities; every example compiles and gives what the README shows.

**Acceptance Scenarios**:

1. **Given** the README, **When** a developer follows its example for masked contract numbers,
   **Then** they get 8-digit identities as shown.
2. **Given** the README's table of alphabets, **When** a developer compares them, **Then** each row says
   which characters, how many bits per character, and when to choose it.
3. **Given** the README's section on Crockford base 32, **When** read, **Then** it explains the letters
   left out (I, L, O, U) and why, and links Crockford's own page.

### Edge Cases

- A suffix of 1 character, or the longest an alphabet allows within 128 bits.
- A length that the prefix and separator fill, leaving no suffix: refused, saying so.
- A creation rate of 1, and one so high that milliseconds are needed.
- One node (no node bits) and the most nodes the length allows.
- Bits left over after time, node and counter (filled at random, so identities from the same step on
  one node still differ in more than their counter).
- An empty prefix with a separator, a prefix without a separator, and neither.
- Text with surrounding whitespace, lower-case letters, or a separator other than the options'.
- Two factories created from equal options in one process (each keeps its own state; equal node ids
  on both may collide, which the README warns about).
- A clock exactly at the epoch, and the last time step of the lifetime.
- Short identities (e.g. 8 digits, about 26 bits) hold a short lifetime at a high creation rate, so
  their epoch is set close to when they are generated (e.g. the masking run of #155), or the lifetime
  has already ended; the README shows this.

## Requirements *(mandatory)*

### Functional Requirements

**Options**

- **FR-001**: Raindrop MUST offer options holding only a developer's choices: prefix (0 to 5 base-36
  characters), alphabet, length (the whole identity: prefix, separator and suffix; the suffix gets what
  is left), lifetime (a duration), creation rate (identities per second
  and node), nodes (how many may run at once), separator (a character or none), and epoch (when the
  lifetime starts; 2026-01-01 UTC unless set).
- **FR-002**: Options MUST be settable until first used by a factory, then locked; a change after
  locking MUST be refused.
- **FR-003**: When options lock, the layout (bits for time, creation sequence and node, seconds or
  milliseconds) MUST be computed from them; options whose lifetime, creation rate and nodes do not fit
  their length and alphabet MUST be refused, naming what was asked for and the shortest length that
  would hold it. Options whose lifetime has already ended at their epoch when they lock MUST be
  refused, with a message saying to set a later epoch.
- **FR-003a**: Every refusal of options MUST explain the arithmetic in plain words: the prefix's
  characters and the separator first, then the suffix's characters and the bits they hold in the
  alphabet, then the bits the lifetime, creation rate and nodes need, and the shortest suffix (and so
  identity) that would hold them; e.g. "The prefix 'FOR' is 3 characters plus the separator '-', so 4
  of the identity's 8 characters are the suffix. 4 Crockford characters hold 20 bits; a lifetime of
  17 years, a creation rate of 32 and 64 nodes need 40. The shortest suffix holding them is 8
  characters (an identity of 12)."
- **FR-004**: The layout MUST NOT be public; the options and the identities are.
- **FR-005**: Options MUST be plain settable values that configuration binding can fill, without
  Raindrop depending on a configuration library.

**Factories**

- **FR-006**: A factory MUST be created from options and a node id; a node id outside the options'
  nodes MUST be refused. There is no static factory and no hidden cache.
- **FR-007**: A factory's clock MUST be replaceable, so tests control time.
- **FR-008**: A factory MUST count time from the options' epoch; when the lifetime has ended it MUST
  refuse to generate, never wrap around.
- **FR-009**: A factory MUST NOT hand out an identity it may already have handed out: it waits for the
  next time step when the creation rate is reached, and never reuses a time step when the clock goes
  backwards.
- **FR-010**: A factory MUST be safe to use from several threads at once.

**Alphabets**

- **FR-011**: Raindrop MUST offer four alphabets for the suffix: Crockford base 32 (digits and capital
  letters without I, L, O and U; the default), the full alphabet (`0`-`9`, `A`-`Z`), digits (`0`-`9`)
  and letters (`A`-`Z`).
- **FR-012**: The bits a suffix holds MUST follow its alphabet and length (a suffix of length *n* in an
  alphabet of *b* characters holds the whole bits of *b*^*n*), and MUST NOT exceed 128.
- **FR-013**: Identities' text MUST sort in the same order as their creation, within one alphabet and
  length (fixed length, padded with the alphabet's first character).

**Text**

- **FR-014**: An identity MUST be written as its prefix, its separator (if any) and its suffix.
- **FR-015**: Text MUST be read back with the options it was written with, giving an equal identity;
  reading MUST work with or without a separator and with or without a prefix, as the options say
  (the locked options give the prefix and separator, so they are not guessed from the text).
- **FR-016**: Reading MUST ignore surrounding whitespace and accept lower-case letters. For Crockford
  base 32 only, I and L MUST read as 1 and O as 0; U MUST fail. Any other character outside the
  alphabet MUST fail with a format error naming it.
- **FR-017**: An identity's node MUST be readable from it, given its options.

**Values**

- **FR-018**: An identity MUST be a value type; creating one allocates at most its text, and comparing
  or hashing two allocates nothing.
- **FR-019**: Identities MUST compare equal when their prefix and suffix are equal.

**Documentation and tests**

- **FR-020**: The README MUST be rewritten: what an identity is made of; choosing options (lifetime,
  creation rate, nodes, length, alphabet, separator, epoch); a table of alphabets (characters, bits per
  character, when to choose); why Crockford base 32 is the default (fewer bits per identity to save space, the reason Raindrop
  was built with it, and no characters to mistake for others); node ids (Service Fabric, a
  Kubernetes note); how the prefix and separator take their characters first; two factories with the same node id; the masked contract numbers of #155 as an
  example.
- **FR-021**: Tests MUST cover, per alphabet: uniqueness at and beyond the creation rate on several
  nodes and threads, time order of values and text, round trips through text with and without prefix
  and separator, refused options, refused text, the clock going backwards, and the end of the lifetime;
  written as test shells and reviewed before code (constitution C5).
- **FR-022**: Performance tests (trait `Category=Performance`) MUST measure allocations and time per
  identity created, compared and read.

**Replacing the old surface**

- **FR-023**: `Profile`, `Profile.Create` and the static `Identity.NewIdentity` MUST be removed, not kept
  beside the new types (Raindrop is unreleased, 1.0.0-beta).

### Key Entities

- **Identity options**: a developer's choices for one kind of identity; locked once used.
- **Factory**: creates identities for one set of options on one node; holds the last time step and
  counter.
- **Alphabet**: the characters a suffix is written in, and so how many bits each character holds.
- **Identity**: a prefix and a suffix; the suffix packs time since the epoch, the node, random filler
  and a counter.
- **Layout** (internal): the bits for each part, and whether time is in seconds or milliseconds.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Per alphabet, 1 million identities generated across 4 nodes and 8 threads (a replaced
  clock moving time on, so the test does not wait out real time steps) contain no duplicate, and on
  each node sort by creation in value and text.
- **SC-002**: Every identity generated in the tests reads back from its text to an equal identity, for
  every alphabet, with and without prefix and separator.
- **SC-003**: The #155 case works: 8-digit identities without prefix or separator, for at least 1,000
  contracts generated within one second, all distinct.
- **SC-004**: Every option combination in the tests that cannot fit is refused with a message that
  accounts for the prefix and separator first, the suffix's bits, the bits needed, and the shortest
  identity that would hold them; none produces an identity.
- **SC-005**: Creating an identity allocates only its text, comparing or hashing allocates nothing, and
  creating, comparing and reading are no slower than today's Crockford identities (measured before the
  change).
- **SC-006**: A developer following only the README creates digit-only contract numbers and Crockford
  identities, and every README example gives the output it shows.

## Assumptions

- **Epoch**: defaults to 2026-01-01 UTC (clarified 2026-11-29), so a default lifetime starts near now
  rather than in 1970; a developer sets their own, e.g. a recent one for short identities.
- **Seconds or milliseconds**: chosen from the options as today (seconds preferred when both fit).
- **Crockford's forgiving reading** (clarified 2026-11-29): I, L and O forgiven, U refused (FR-016);
  hyphens inside a suffix are not ignored, since a hyphen may be the separator; Crockford's check
  symbol is left for a later spec.
- **Letters only** means all 26 capital letters (clarified 2026-11-29).
- **Prefix** keeps today's rules (up to 5 base-36 characters, upper-cased; clarified 2026-11-29) and
  may now be empty; its history (Biometria) is told in the README.
- **Node ids** stay a number per running node; resolving them from a host stays an example, not part of
  the package.
- **Not here**: storing or registering identities; identities longer than 128 bits; publishing the
  package to nuget.org.
