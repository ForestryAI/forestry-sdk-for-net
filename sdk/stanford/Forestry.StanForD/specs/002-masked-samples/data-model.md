# Data model: Masked StanForD samples

See [research](research.md) for the reasons (R-numbers). No real value appears in this document.

## Element rules (`masking/src/rules.json`, committed, R12)

| Field | Meaning |
|---|---|
| `match` | an element or attribute name, or `parent/name`; `@name` for an attribute |
| `rule` | `keep`, `remove`, or a masking kind (R13) |
| `note` | why, for the reviewer (e.g. "a measurement", "Sender's, not Harvesting's") |

Every element and attribute in a document needs a rule; otherwise the document is refused (FR-014).

## The mapping (`<staging>/mapping.json`, outside the repository, R11)

Keyed by real values, by kind, not by file:

| Part | Holds |
|---|---|
| `contracts` | real contract number → masked 8-digit Raindrop identity |
| `labels` | per kind (`Operator`, `Business`, …): real value → `<Kind> <n>`, and the next `n` |
| `codes`, `guids`, `emails`, `phones` | real value → its mask |
| `names` | real file and folder names → masked ones |
| `objects` | real forest object identity → pivot (first coordinate), angle (degrees), target (latitude, longitude), altitude offset |

The deny list is the real side of every part (R16). Lost mapping: masks change on the next run (spec,
edge cases).

## Coordinate transform (per forest object, R14)

1. `east, north` = metres from the pivot: `(longitude - pivotLongitude) × cos(pivotLatitude) × 111,320`,
   `(latitude - pivotLatitude) × 110,540`.
2. Rotated by the object's angle.
3. Back to degrees around the target, with the target's latitude in the cosine.
4. Altitude + the object's offset. Decimals as in the original.

Distances between an object's stems stay within 0.5 m of the originals' (R17).

## Samples layout

```text
samples/stanford/documents/<masked contract>/
├── harvesting/<yyyy-MM-dd-HHmm>.hpr.gz        … and one <…>.hpr.xml (the smallest document)
├── forwarding/<yyyy-MM-dd-HHmm>.fpr.gz        … and one <…>.fpr.xml
└── harvesting-quality/<yyyy-MM-dd-HHmm>.hqc.gz … and one <…>.hqc.xml
```

Committed: the `.xml` documents only. The `.gz` documents are ignored by git and stay on the
developer's machine (clarified 2026-11-30); a plain XML is also there as its `.gz` twin.

## States of a masking run

**Read** (a staging document) → **checked against the rules** (an unknown element: **refused**,
reported, not written) → **masked** (mapping read and extended) → **written** (gzip; plain XML once per
message) → after the run: **deny-list test** → **developer's review** → **committed**.
