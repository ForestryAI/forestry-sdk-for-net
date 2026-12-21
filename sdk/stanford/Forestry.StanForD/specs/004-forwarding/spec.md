# Feature Specification: Forestry.StanForD.Forwarding, what lies at which landing

**Feature Branch**: `stanford-004-forwarding`

**Created**: 2026-12-16, rewritten 2026-12-17 around transport

**Status**: Agreed 2026-12-17, ready for the plan (much is unknown, see "What we don't know")

**Issue**: not created yet

**Input**: User description: "StanForD Forwarding we can start here." Then, after reading Skogforsk's documents:
forwarding gets raw materials to landings for pickup by transport vehicles, and a transporter should need to know little
more than "this landing has goods for this contract, going to this terminal". Then: "Please rewrite but there are many
unanswered questions and very hard to find information online. Harvesting is easier to understand whereas Forwarding
ought to be more geared to helping the transport process. How much is unclear i.e. when Road Condition in the Location
definition isn't set." Then feedback: the terms are unclear, and "assortment" is not needed; no `Load` metric, its
information flattened onto the partial load; an object either has an end date or not, rather than a status. Later the
same day: products are cutting instructions, transport works with tradable goods, and "assortment" is the common name
for those after all.

## Context

A harvester cuts stems into logs and leaves them in the forest. A forwarder collects the logs and puts them in piles by
a road, at a **landing**. Trucks fetch them there. This spec reads the forwarder's document, StanForD's Forwarded
Production message (`fpr`), to answer one question first:

> **What has been put at which landing, for which delivery?**

### From tree to landing

| Step | StanForD | What it is |
|---|---|---|
| What tree is this? | Species group (`SpeciesGroupDefinition`) | The harvester's operator picks it for each tree, e.g. spruce |
| What is cut from it? | Product (`ProductDefinition`) | A cutting recipe for one species group: lengths, diameters, prices, with a name, info, group and destination |
| What came out? | Log (`Log`) | One piece of wood, made to one product. The stem is the tree it was cut from; both are recorded |
| What goods is it? | Assortment (`ProductInfo`, `DeliveryInfo`) | The tradable goods, e.g. conifer pulpwood. Bundles the products that are traded as the same thing |
| What is moved together? | Delivery (`DeliveryDefinition`) | Goods going to one destination; in practice, one assortment |
| Where is it put? | Landing (`LocationDefinition`) | A place by a road. Belongs to one object, and through it to a contract |
| On which trip? | Load (`Load`) | One trip by the forwarder. It can carry several deliveries, to one or more landings |
| How much? | Partial load (`PartialLoad`) | One delivery at one landing, on one trip. The only element of the forwarder's document with a volume |

Many assortments can lie at one landing. A partial load has exactly one delivery and one landing, which makes it the
smallest piece of the answer.

Skogforsk's *Introduction to StanForD 2010* (draft 2020-08-20, p. 49) describes the same use: to plan transport from
forest to industry, take the volume from the loads, the content and destination from the delivery, and the position from
the location. So what lies at a landing is a sum of partial loads.

### The harvester cuts products, transport moves assortments

These two are easily mixed up, since StanForD gives them similar fields:

- A **product** is specific. It tells the harvester how to cut: one species group, with lengths, diameters and prices.
- An **assortment** is more abstract. It is **tradable goods**, such as conifer pulpwood, and bundles every product that
  is traded as the same thing. How each log was cut no longer matters. Its value in a document is the **assortment
  code**, such as `100-6`.

```text
cutting instructions (harvester)          tradable goods                   transport
────────────────────────────────          ──────────────                   ─────────
product "Massaved", pine    ─┐
                             ├─ assortment ───▶ 100-6, conifer pulpwood ─▶ delivery to one destination
product "Massaved", spruce  ─┘
```

**The transport process works with assortments, not with products.** A delivery is therefore not a product under another
name: it is one assortment on its way to one destination. It may list the products behind it, but for 265 of 371 partial
loads it does not.

The bundling is industry practice, not a rule in StanForD, which lets a delivery combine any products. In the samples
every delivery that names its products has products of one assortment only (106 partial loads, original documents).

The same code has a different name at each step, which makes it hard to follow. The documentation calls it the
assortment code. The members keep StanForD's names, since the fields are free text and only industry use makes them an
assortment code (P5):

| Where | Name | Source |
|---|---|---|
| The harvester's document | `ProductInfo` | StanForD 2010 |
| The forwarder's document | `DeliveryInfo` | StanForD 2010 |
| Skogforsk's Swedish names for the two | *Produktkod*, *Leveranskod* | Introduction, appendix 3 |
| Trade and measurement in Sweden | *Handelssortiment* | Sortimentsstrukturen, p. 4 |

"Product code" is avoided, since it sounds like the cutting instruction.

Skogforsk documents the use in *Introduction to StanForD 2010*: both fields have the comment "Today normally assortment
code (SSTE)" (appendix 3). Its example merges pine and spruce pulpwood, two products with the code 1000, into one
delivery, since they go to the same industry (pp. 53-54). The same introduction says that StanForD 2010 replaced the
term *assortment* with *product* (p. 2), which is probably why the two are mixed up.

From the assortment to the exact cutting instruction, there are three levels:

| Level | Field | Example | Set by |
|---|---|---|---|
| The assortment | `ProductInfo`, the assortment code | `100-1` for both products | The logging organisation |
| The cutting instruction | `ProductUserID` | `Mskog_Barrmassa_GRAN`, `Mskog_Tallmassa_TALL` | The logging organisation |
| Its version in one machine | `ProductKey` | 4157, 4181 | The machine; a changed product gets a new key |

In the samples one `ProductUserID` always has one assortment code. It is free text, so it tells products apart, but the
species is read from the species group, not from it. Forwarding is linked to harvesting by assortment code for 366 of
371 partial loads, by the user ids of the products a delivery lists for 33, and by the delivery's own user id for none
(original documents, 2026-12-17). So the assortment code is the only link that works in general.

### What is lost on the way to the landing

Products on one machine can share an assortment code. The masked harvesting samples have 19 such cases (counted
2026-12-17; the last two kinds are read from the products' names, so they are likely, not certain):

| What differs between the products | Cases | Example |
|---|---|---|
| The species | 10 | `100-6`: one product for pine, one for spruce, both called "Massaved" |
| Nothing that matters: the same product, edited or loaded again, with a new key | 4 | `104-1`: two products identical but for their key |
| The part of the stem, the butt log or another | 3 | `011-BOL` |
| How it was cut, trees in bunches or one by one | 2 | `103-2` |

Prices and size limits can differ too, but the samples hold no price lists.

A delivery has one volume for all its products, so this difference is lost. It may list its products, but never their
shares: 265 of 371 partial loads name none, 81 name products of one species, and 25 name products of several species.

Harvesting still has it, since every log has its species. About 20% of the harvested volume has an assortment code that
mixes species; for the rest the code is enough. For the mixed part, harvesting gives an estimate: where a contract cut
239 m³ of spruce and 121 m³ of pine as `100-6`, its `100-6` at the landing is probably two thirds spruce.

### From stump to receipt

How the wood is followed after the harvester. Three public documents are the sources here and in the next section:
*Introduction to StanForD 2010* (draft 2020-08-20), *Sortimentsstrukturen i VIOL 3* (version 1.0, 2021-09-10) and *VIOL
Koder* (version 11.2, 2025-02-06).

| Step | What happens | The wood is known by | Source |
|---|---|---|---|
| 1. Cut | The operator chooses the tree and its species group. The machine's computer chooses among that species group's products, by lengths, diameters and prices | Species group, product and assortment code, per log | **Likely**, from StanForD's structure |
| 2. Forwarded | Wood is put at a landing per delivery | Assortment code and destination, per partial load | Introduction, pp. 53-54. In the samples all partial loads have the code, 332 of 371 the destination |
| 3. Sent and measured | A truck takes it to a terminal or an industry, where it is measured | Assortment code: it is always the *handelssortiment* that is sent and measured | Sortimentsstrukturen, p. 4 |
| 4. Reported | One assortment holds one or more finer products, the lowest level that is measured and reported | Assortment code, and the finer products in it | Sortimentsstrukturen, p. 4 |
| 5. The seller's receipt | | Probably as in step 4 | **Not confirmed**: we have not seen a receipt (U10) |

So the assortment code follows the wood all the way, while species and exact product are known only in step 1. It is the
code to join harvesting and forwarding with transport and measurement later. The finer product in step 4 is not
StanForD's product: the same word, another thing.

### An example of working with scattered documentation

StanForD's schema describes every element, but not always how it is used. All it says of `ProductInfo` and
`DeliveryInfo` is: free text, normally used by the logging organisation, no constraints on how. What they hold in
practice is documented, but elsewhere, and partly only in Swedish. We first guessed it from the samples and found the
documents afterwards. Both are shown, since a reader of other elements will have to do the same.

| Step | Guess | What the samples showed | What the documents say |
|---|---|---|---|
| 1 | The free text holds a code | All 75,317 logs with a classified product have one, in three forms: `100-6`, `012-JGA`, `011-BOL-2` | Confirmed for Sweden: "normally assortment code" (introduction, appendix 3) |
| 2 | Harvester and forwarder write the same code | 366 of 371 partial loads, in the original documents | Confirmed: the same comment on both fields |
| 3 | The first two digits are the kind of wood | Product names fit | Confirmed: 01 sawlogs, 10 pulpwood, 28 small sawlogs, 43 stem parts, 50 fuelwood (VIOL Koder, p. 12; 50 on p. 11). All eight kinds in the samples are listed |
| 4 | The third digit is the species | It fits the stem's species group for 75,124 of 75,317 logs; the other 193 are aspen codes on stems called "other broadleaved" | Confirmed, with a limit: where species does not matter, the position means something else (VIOL Koder, p. 13). 0 is conifers, 1 pine, 2 spruce, 3 broadleaved, 4 birch, 5 aspen, 9 mixed (official list of papiNet codes, version 56.0, p. 74) |
| 5 | What follows the dash is a variant, or the receiver when it is letters | A few product names resemble the letters | Confirmed: `012-2` is thinner and `012-3` coarser spruce sawlogs than `012-1` (Sortimentsstrukturen, p. 7), and a code for one industry holds its place, industry or company (p. 8) |

`104-1` is therefore birch pulpwood: `10` pulpwood, `4` birch, `-1` the first variant. All 4,879 logs with that code
come from birch stems. Changing one part at a time shows the pattern:

| Assortment code | Kind of wood | Third digit | Means | In Swedish |
|---|---|---|---|---|
| `100-1` | 10 | 0 conifers | Conifer pulpwood, pine and spruce together | Barrmassaved |
| `102-1` | 10 | 2 spruce | Spruce pulpwood | Granmassaved |
| `103-2` | 10 | 3 broadleaved | Broadleaved pulpwood | Lövmassaved |
| `104-1` | 10 | 4 birch | Birch pulpwood | Björkmassaved |
| `105-1` | 10 | 5 aspen | Aspen pulpwood | Aspmassaved |
| `012-1` | 01 | 2 spruce | Spruce sawlogs | Gransågtimmer |
| `282-JGA` | 28 | 2 spruce | Small spruce sawlogs | Klentimmer, gran |

**The pattern is a habit, not a rule.** The codes have kept their old form, but in the present system they have no
built-in logic and need not be four characters long (Sortimentsstrukturen, p. 3). A code seen today can be read this
way; one made tomorrow may not follow it.

What this package does with it, and with every guess like it:

1. **The value is stored as written.** A wrong reading then costs a query, not the data.
2. **The source is given**: the document and page, or, for a guess, its evidence and how to repeat the count.
3. **Only queries interpret it.** The README may show grouping by the third digit, with the reservation beside it; no
   member is called species because of it.
4. **Someone who knows can correct it** (U5, FR-018).

**What forwarding cannot say**: what is at the landing now. It tells what was put there, not what a truck has taken.
That needs transport data, which is a later area of this SDK.

## What we know

Counted 2026-12-17 on the samples: 217 documents, 6 contracts with one machine and one landing each, 242 different
loads of 371 partial loads, message versions 3.1 to 3.6. Six contracts are too few to say how the industry works; they
show what can happen.

### How much a transporter gets

| Needed for a pickup | Filled in, of 6 landings | Of 371 partial loads |
|---|---|---|
| Contract | 6 | 371 |
| What it is (`DeliveryInfo`, the assortment code) | 6 | 371 |
| Volume | 6 | 371 (18 of them 0) |
| Where it is going (`DeliveryDestination`) | at least partly on all 6 | 332 |
| Coordinates of the landing | 5, on one of them not in every document | 316 |
| Number or name of the landing | 4 | 216 |
| The delivery's name in plain words | 2 | 146 |
| Weight | 1 | 40 |
| **Road condition** | **0** (missing on 4, empty on 1, only dashes on 1) | 0 |

### What surprised us

| Finding | Counted | What it means here |
|---|---|---|
| Some control systems repeat all loads so far in every document | One system's 95 loads appear 5,040 times; the other 147 loads once each. Copies are identical | Adding up what is read is wrong until copies are removed. Copies must share an `Id` |
| **Some machines start delivery keys again at 1 in every document** | 4 of 6 machines; 16 of their 30 keys stand for different assortment codes in different documents (see "What a delivery key is") | Across documents, what lies at a landing must be grouped by the delivery's values, never by `DeliveryKey` |
| **A finished delivery may not be finished** | One control system sets the end date of a delivery at a landing (`ForwardEndDate`) to the latest unloading. After 375 of its 387 end dates, more loads came | That date is not read as "finished" |
| The object's end date looks reliable | 5 of 6 contracts have one, each only in the last document | It is the best signal that nothing more is coming |
| **The object's start date may be the document's** | On 2 of 6 contracts every document gives its own creation time as the start date | Carried as written; how long forwarding took is counted from the first unloading |
| **An object key may always be 1** | On the same 2 contracts | One machine's ends on two contracts could share an `Id`: copies of `ObjectEnd` are removed by `Id` and contract |
| The assortment code connects forwarding to harvesting | In the original documents, 366 of 371 partial loads have a code that the harvester on the same contract also used (`ProductInfo`) | Cut and forwarded volume can be compared per assortment code. Masking breaks this in the samples (FR-021) |
| Volume is estimated | 155 partial loads from the harvester's document; 216 marked as the operator's manual estimate, also the 40 that were weighed | The method is carried, so an estimate is not taken for a measurement |
| Over bark and under bark can be the same number | All 106 partial loads that have both | One of them is not a real volume |
| Load keys can be long | 46 of 242 have 18 digits; every other key fits an `int` | `int` is too small |
| An unloading time can be later than the document's creation time | 46 of 242, usually by less than half a minute | Nothing may assume the order |
| **The offset from UTC may be missing in practice** | The same 2 of 6 contracts write `+00:00`, in January and February, where StanForD asks for local time with its offset | Read as written. If it was local time, the UTC times are an hour late; the documents do not say |

### What a delivery key is

A delivery key should be like any definition key: when an instruction becomes a definition, or a definition is changed,
it gets a new running number from that machine. The introduction describes the key in two places, which answer different
questions:

| Text | Question | Answer |
|---|---|---|
| "Ascending number [...] updated if DeliveryDefinition is modified in any way, must be unique for specific MachineKey" (p. 9) | How is a key created? | Once per definition, with a new number when it changes. The text also says "for each species group", probably copied from the species group's row |
| "One DeliveryKey registered for each unloading (load dataset)" (p. 51) | How is a key used? | Each partial load refers to one delivery. The key is not new: in the introduction's example, key 13 is used for two unloadings at different landings (p. 54) |

The schema agrees with the first: set when a definition is created or modified, a running number recommended, reset only
when the machine key changes. The samples, counted per machine on 2026-12-17:

| Machines | Delivery keys | What they do |
|---|---|---|
| 2 of 6 (110 documents) | 1088-1096 and 2191-2226 | As StanForD says. One key serves many partial loads, and none changes meaning |
| 4 of 6 (107 documents) | 1, 2, 3 ... | Every document starts again at 1 and has as many deliveries as partial loads (225 of each) |

The four may have read the second text as "a new key for each unloading". **That is a guess**: none of their documents
has two partial loads of the same delivery, so the samples cannot show it (U9).

Within one document the key always works, and that is where this package uses it: to find a partial load's delivery. A
partial load repeated in several documents has the same delivery key and assortment code every time.

### How a delivery comes to be

The 2006 *transportobjekt* (Skogforsk, Resultat 9, 2006) was put together by the forwarder's operator from the
harvester's price matrices. StanForD 2010 divides it into delivery and location. Today a forwarder starts on an object
from office instructions (`fdi` and `foi`), from the harvester's document, or by hand (introduction, pp. 35 and 78-79).
A harvester's document has no deliveries or landings, so the operator then defines them. This is a likely reason why
landings are filled in so differently, but the documents do not say which way was used.

## What we don't know

Little is published about how forwarding is done in practice. Until a question is answered, the rule is the same:
**carry what the document says, leave empty what it does not, and never interpret a guess** (constitution S0). An answer
later adds to the package without changing what is already stored.

| # | Question | What we do meanwhile | Who could answer |
|---|---|---|---|
| U1 | Who fills in road condition, and with which codes? StanForD calls it free text without a standard. VIOL Koder (p. 28) has a road standard of four digits: how much weight public roads bear, access to private roads over the year, how a truck with a trailer gets through, and where it can turn. Beside it are separate lists for reloading to a trailer, snow ploughing and strip road (p. 29), and Södra, a Swedish forest owners' association, describes all of them as one code of seven digits. It is probably what the element is meant to hold. The `----` in the samples may be its four digits left empty, which is a guess | `RoadCondition` as written, empty when missing. The README points to the road standard; nothing is decoded, no default such as "passable" | Transport planner, Skogforsk |
| U2 | When road condition is missing, does the transporter get it elsewhere (a phone call, an instruction, a map)? | Nothing: missing says nothing about the road | Transport planner |
| U3 | Is one delivery at one landing one pile? The introduction describes it so, but does not require it | Never called a pile | Forwarder operator |
| U4 | Who decides what a delivery contains: the office or the operator? | The delivery as written | Forwarder operator, Skogforsk |
| U5 | Is the assortment code always in `DeliveryInfo`, also outside Sweden? The documents found are about Sweden | `DeliveryInfo` as written, documented as Swedish use, not as standard | Skogforsk |
| U6 | Is the object's end date really the end, also when a forwarder returns later? | The date as written, with the document's time (FR-010) | Contractor |
| U7 | How exact is the volume when a truck comes? | Method and unit are carried; no correction | Contractor, terminal |
| U8 | Do transporters want volume or weight? Weight is rare here | Both, when present | Transport planner |
| U9 | Why do some machines start delivery keys again at 1 in every document: is it per document or per unloading? | Group by values (FR-006) | Skogforsk |
| U10 | Does the seller's measurement receipt show the assortment code, and the finer products in it? (see "From stump to receipt") | Nothing depends on the answer | Terminal, seller |

## Questions the data must answer

Every member must serve a query (constitution C3). Confirmed by the developer, 2026-12-17.

| Group | Question | Who asks |
|---|---|---|
| **F1. At the landing** | What has been put at this landing, per delivery, how much, and when was the latest? | Transporter, transport planner |
| **F2. For this receiver** | What is on its way to this terminal, from which landings? | Transport planner, terminal |
| **F3. Ready** | Is forwarding finished on this object? | Transport planner |
| F4. Left in the forest | How much of what was cut, per assortment code, has reached a landing? | Coordinator |
| F5. Trips | Trips, distance and volume per trip, per machine and operator | Forwarding contractor |
| F6. Trust | How was this volume found? | Everyone above |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - What has been put at which landing (Priority: P1)

A transport planner asks what has been put at a landing and gets, per delivery, the contract, what it is, where it is
going, how much, and the time of the latest unloading, with each trip counted once however many documents repeat it.

**Why this priority**: it is what forwarding is for, and it is useful alone.

**Independent Test**: read a short document with one landing and two deliveries, and a later document repeating the
loads and adding one. Remove copies by `Id`, group by landing and delivery, and check the sums.

**Acceptance Scenarios**:

1. **Given** a partial load at a landing, **When** read, **Then** it has the landing, the delivery, the contract found
   through the landing's object, the volume and the unloading time, without a join.
2. **Given** machine key `M`, load key `12` and partial load key `2`, **When** read, **Then** its `Id` is `M_12_2`, in
   every document that repeats it.
3. **Given** an 18-digit load key, **When** read, **Then** the member and the `Id` have every digit.
4. **Given** two documents where delivery key 3 stands for different assortment codes, **When** grouped as the README
   shows, **Then** the assortment codes are kept apart.
5. **Given** an unloading time of `14:30+02:00`, **When** read, **Then** it is `12:30` UTC.
6. **Given** a partial load naming a landing or delivery the document does not define, **When** read, **Then** it fails,
   naming what is missing.

---

### User Story 2 - Nothing filled in is not the same as nothing there (Priority: P1)

A transport planner sees at once which facts a landing lacks, and never reads a missing road condition, coordinate or
volume as a fact.

**Why this priority**: a truck sent on a guess costs more than a question. Road condition was missing everywhere we
looked.

**Independent Test**: read a short document with one fully described landing and one with only its required elements.

**Acceptance Scenarios**:

1. **Given** a landing without road condition, **When** read, **Then** the member is empty and nothing fails or warns.
2. **Given** a road condition of `----`, **When** read, **Then** it is kept as written.
3. **Given** a landing without coordinates, **When** read, **Then** they are empty, not 0, which is a place in the sea.
4. **Given** a partial load with only volume under bark, **When** read, **Then** the other volumes are empty, not 0.
5. **Given** a partial load with three volume categories, **When** read, **Then** each is on its own member.
6. **Given** a volume category StanForD does not define, **When** read, **Then** it fails, naming it, or is ignored if
   so configured, and never ends up on another member.

---

### User Story 3 - Is forwarding finished? (Priority: P2)

A transport planner asks whether more is coming to an object's landings.

**Why this priority**: it decides whether a truck can clear a landing, but US1 is useful without it.

**Independent Test**: read two documents of one object, only the second with an end date, and check that one end comes
out.

**Acceptance Scenarios**:

1. **Given** a document whose object has an end date, **When** read, **Then** one `ObjectEnd` comes out with the object,
   its contract and the end date.
2. **Given** a document whose object has no end date, **When** read, **Then** no `ObjectEnd` comes out.
3. **Given** a last document with an end date and no new loads, **When** read, **Then** the `ObjectEnd` still comes out.
4. **Given** an end date on a delivery at a landing (`ForwardEndDate`), **When** read, **Then** it is not used, and the
   README says why.

---

### User Story 4 - Try it on the samples (Priority: P2)

A newcomer runs a sample and sees what was put at each landing in the masked documents, and which facts are missing.

**Why this priority**: people who know transport can only answer "What we don't know" if they have something to look at.

**Independent Test**: follow the README on a clean checkout.

**Acceptance Scenarios**:

1. **Given** a clean checkout, **When** the sample runs, **Then** it writes the metrics as JSON Lines and prints each
   landing with its deliveries, volumes and missing facts, copies removed.
2. **Given** the README, **When** a newcomer looks for how to add up volume, **Then** the warning about copies comes
   before the first sum.
3. **Given** the masked samples, **When** harvesting and forwarding are compared per contract, **Then** assortment codes
   match as in the originals.

---

### User Story 5 - The contractor's trips (Priority: P3)

A forwarding contractor sees trips, distance and volume per trip, for each machine and operator.

**Why this priority**: useful, but not for transport.

**Independent Test**: read a short document with one load of two partial loads, and count trips and distance as the
README shows.

**Acceptance Scenarios**:

1. **Given** a load of two partial loads, **When** read, **Then** both have the load's key, number, operator, unloading
   time and distance.
2. **Given** the README, **When** a reader looks for distance, **Then** it shows counting it once per load key.

### Edge Cases

- **A partial load with volume 0** (18 in the samples): kept, as 0.
- **A partial load without volume or weight** (allowed): comes out with both empty.
- **A load whose partial loads are at landings of different objects** (allowed, none in the samples): each partial load
  has its own landing, object and contract, so one trip can serve two contracts.
- **Several landings for one object, several objects in one document** (allowed, none in the samples): each partial load
  follows its own landing. Tested with fragments.
- **An object without a contract number**: warns, fails or is ignored as configured, as in Harvesting.
- **Landing and object keys starting again** (four of the six landings have key 1, two of their objects key 1 too): a
  landing is told apart by contract, machine, object and key together, never by key alone.
- **A landing described differently in different documents** (one sample landing loses its coordinates and user id in
  its last document): each partial load has what its own document says. The README's example takes the latest value that
  is not empty.
- **Load keys starting again** (against StanForD): two partial loads share an `Id`; a limit, as for stems. The unloading
  time tells them apart, for a fingerprint later.
- **A machine that both harvests and forwards**: a partial load and a log may have the same `Id` text; they are
  different metrics and never share a collection.
- **More loads after an object's end** (a forwarder returning): the `ObjectEnd` stands, and later unloading times show
  it.
- **Several objects or machines on one contract**: the contract is finished only when each has ended; one `ObjectEnd`
  speaks for one machine's object.
- **Definitions after the loads**: against the schema's order; fails as undefined.
- **A harvesting document** given to Forwarding, or the reverse: no metrics of the wrong kind.

## Requirements *(mandatory)*

### Functional Requirements

**What comes out**

- **FR-001**: A package of its own, Forestry.StanForD.Forwarding, built on Forestry.StanForD as Harvesting is, MUST read
  Forwarded Production documents into two flat metrics: `PartialLoad`, which carries its load's information, and
  `ObjectEnd`. There MUST be no metric for a load.
- **FR-002**: A partial load's `Id` MUST be `{MachineKey}_{LoadKey}_{PartialLoadKey}` and an object end's
  `{MachineKey}_{ObjectKey}`, replaceable by configuration as in Harvesting (constitution C1).
- **FR-003**: `LoadKey` and `LoadNumber` MUST hold at least 18 digits. Forestry.StanForD's identification MUST accept
  such keys, and every `Id` Harvesting builds MUST stay the same.
- **FR-004**: The package MUST NOT remove copies: it reads one document and cannot know the others. Copies MUST have the
  same `Id` and values, except for members describing the document.

**`PartialLoad`: landing, delivery, volume**

- **FR-005**: It MUST have its landing: key, user id, name, info, road condition, and coordinates with their reference
  system, signed as Harvesting's.
- **FR-006**: It MUST have its delivery: key, user id, name, info, version, destination and density. The documentation
  MUST say that `DeliveryInfo` holds the assortment code by Swedish use, not by standard, and that deliveries are
  grouped by these values across documents, not by `DeliveryKey`, which is only safe within one document.
- **FR-007**: It MUST have its object (contract number, object key, name, user id), found through its landing, its
  unloading time and the document's creation time in UTC, and the machine, operator and logging contractor, all named as
  in `Stem` and `Log` so that the same filter works on both.
- **FR-008**: It MUST have a member for each of StanForD's five volume categories, weight at loading and at unloading,
  the number of items, the units, and how the volume was found (estimation method and unit). Several categories in one
  partial load MUST be read, though the newest schema allows one.
- **FR-009**: It MUST have its load's key, number and distance from the last unloading. The distance is the trip's, the
  same on each of its partial loads: the documentation MUST say so and show how to count it once (9 of the samples' 242
  loads have both a distance and several partial loads).

**`ObjectEnd`**

- **FR-010**: It MUST have the object, contract, machine, start date, end date and the document's creation time, and
  come out only when the object has an end date, also from a document without loads. The end date MUST NOT be on partial
  loads: one of the samples' five end dates came in a document without any new partial load, and would be lost when
  copies are removed.

**Missing and unknown**

- **FR-011**: Whatever the document does not say MUST be told apart from a value. Optional numbers, dates and
  coordinates MUST be nullable (`decimal?`, `int?`), so that a missing one is `null` and 0 is always a 0 someone wrote;
  text is empty. No optional value may fail or warn when missing, except the contract number as configured.
- **FR-012**: Free text (`RoadCondition`, `LocationInfo`, `DeliveryInfo`, `DeliveryDestination`) MUST be kept as
  written: no trimming, codes or defaults. Members MUST keep StanForD's names. How the Swedish market uses a field MUST
  be in the member's documentation and in every example that shows it, told apart from what StanForD says, and never in
  a member's name.
- **FR-013**: A missing machine key, load key, partial load key, unloading time or creation date, or an undefined
  landing, object, delivery or operator, MUST fail, naming it. A missing operator key, load number or machine
  user id, which StanForD requires, MUST also fail by default, and MUST each be possible to allow by configuration.
- **FR-014**: An unknown category MUST fail by default or be ignored if configured, never guessed. The reactions to a
  machine key that is not a GUID and to a missing contract number MUST be configurable, with Harvesting's defaults.

**Around the package**

- **FR-015**: Both metrics MUST be writable as JSON Lines, a missing number as `null`, never 0.
- **FR-016**: Memory MUST NOT grow with the number of loads (constitution C5).
- **FR-017**: The README MUST start from the landing question, show how to answer it, and warn about copies before any
  sum. It MUST have the table of how much is filled in, say that it describes six contracts, and say that volumes are
  often estimates and that over and under bark can be the same number.
- **FR-018**: The README MUST list what is not known (U1-U10) and ask readers who know to answer. It MUST show the
  assortment code as an example of reading StanForD where the schema says little: each step with its evidence and
  source. It MUST say that reading meaning into free text is left to the client, and that optional industry policies may
  come later (P6). It MUST also say that a partial load does not tell which products or species it holds, and how
  harvesting's logs give an estimate.
- **FR-019**: The table of how often forwarders send documents MUST move from Forestry.StanForD's README to this
  package's.
- **FR-020**: A sample in `samples/stanford/forwarding/` MUST read the masked documents and print what was put at each
  landing.
- **FR-021**: Masking MUST keep assortment codes in `DeliveryInfo`, as it already does in the harvester's `ProductInfo`,
  when the harvester on the same contract used the code; any other text stays masked. The developer MUST review the new
  samples before they are committed (constitution S1).
- **FR-022**: The package MUST follow constitution 3.1.0, agreed with this spec, which brings Forwarding into scope and
  lets a single value be nullable.
- **FR-023**: The package MUST be built and tested in CI as Harvesting is. Publishing it is a release of its own.

### Key Entities

- **Partial load** (metric): wood unloaded at one landing for one delivery, on one trip. Carries the trip's information.
- **Object end** (metric): forwarding on one machine's object has ended.
- **Landing, delivery, object, operator, machine**: read only to describe the metrics; never come out themselves.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All 217 masked samples are read without failure or configuration: 5,755 partial loads, which
  are 371 when counted by `Id`, of 242 trips when counted by load key.
- **SC-002**: With copies removed, the samples give 45 combinations of contract, landing, assortment code and
  destination, and their volumes add up to those in the documents.
- **SC-003**: No missing value comes out as 0. The README's table of how much is filled in can be reproduced from the
  metrics alone.
- **SC-004**: 5 of the 6 contracts have an `ObjectEnd`, one each.
- **SC-005**: In the masked samples, as in the originals, 366 of 371 partial loads have an assortment code the harvester
  on the same contract used.
- **SC-006**: Every `Id` and test of Harvesting is unchanged.
- **SC-007**: Reading a document with 100 times as many loads uses no more memory.
- **SC-008**: A newcomer sees what was put at each landing within 5 minutes of cloning, following only the README.
- **SC-009**: At least one person who works with forest transport has looked at the sample's output and commented on
  "What we don't know".

## Decisions

Made with the developer, 2026-12-17 and 2026-12-18.

| # | Decision | Why | Status |
|---|---|---|---|
| P1 | The assortment code (`DeliveryInfo`), and no products or species, on a partial load | All have the code; 265 of 371 name no product. 25 name products of several species, which tells that the species are mixed but not how much of each, so it cannot be added up. Harvesting's logs can | Decided; the reason corrected later the same day |
| P2 | Missing numbers are `null` (nullable C# types), unlike Harvesting's 0 | 18 partial loads have a real 0, and 265 have one category only. Reading and JSON Lines already support it, and Kusto leaves nulls out of averages | Decided |
| P3 | No `Load` metric: its information is on each partial load | The developer's feedback, 2026-12-17. A load has no object or landing of its own, so a load across contracts stops being a problem. The price is that distance must be counted once per load key | Decided |
| P4 | An end date or none: `ObjectEnd` comes out only when there is one, as a metric of its own | The developer's feedback, 2026-12-17. It never changes, so removing copies cannot lose it, and "is it finished?" is whether a row exists | Decided |
| P5 | Members are lifted from StanForD with their names; Swedish use is explained in their documentation and in examples | The developer's feedback, 2026-12-18. `DeliveryInfo` is free text that happens to hold an assortment code by industry use | Decided |
| P6 | Policies that read industry practice are not in this package's first version | The developer's proposal, 2026-12-18. There are several, and some concern Harvesting too, so they are work of their own (see "Industry policies, later") | Decided |

### Industry policies, later

The package carries free text as written. A later feature can add policies that read a market's practice into it. They
are **optional**: nothing changes for a client who does not add them. What they read goes to members of their own, never
over the StanForD value, and a text that does not fit leaves those members empty.

| Candidate | Reads | What is known | What is not |
|---|---|---|---|
| Assortment code | `DeliveryInfo`, and Harvesting's `ProductInfo` | Kind of wood, species and variant, such as `104-1` ("An example of working with scattered documentation") | Codes of a single industry, and use outside Sweden (U5) |
| Road condition | `RoadCondition` | Swedish codes, not StanForD's: the road standard in VIOL Koder (p. 28), with bearing, access over the year, passability with a trailer and turning; then reloading, snow ploughing and strip road (p. 29). The papiNet code list (version 56.0, pp. 69-70) has the same as four properties of a landing | Whether forwarders write four digits or all seven, and in which order. No sample has a value to test with (U1) |
| Contract number | `OperationalContractNumber`, also in Harvesting | Today only a missing one is reacted to | Which form a valid one has, and a public source for it |

## Assumptions

- Copies are removed when storing, by a later Forestry.ADX.StanForD spec, as for Harvesting. Proposed order: this spec,
  tracing (#239), then that one, which also gets a Kusto function for what was put at each landing.
- **Out of scope**: policies for industry practice (P6); what has been picked up (transport data); `LogTransport`,
  `TrackCoordinates`, `LoadChange` and sub-objects (no sample has them on loads); `ForwardingStatus` (see "What
  surprised us"); scales, user-defined data, `Extension`, forwarding quality control (`fqc`) and the instructions `fdi`
  and `foi`.
- Schema V4p1 is followed; older documents are read as in Harvesting, without a version check.
- Volumes are kept as written, never converted between categories or to weight.
- Counts of what is filled in hold for the originals too. Only the link between assortment codes is lost by masking.
