# ARCHITECTURE.md — Forestry Raindrop

The truth is Raindrop's spec-kit silo: `specs/001-identity-options/` (spec, research R1-R16) and the
constitution in `.specify/memory/constitution.md`. This page summarizes the design; it does not add to
it.

## 1. Purpose

Identities unique across nodes without external resources (constitution C0), sorting by creation
(C1), cheap to create and compare (C4), never handing out a duplicate (S0).

## 2. Shape

```text
IdentityOptions (settable)  --first IdentityFactory or Identity.Parse-->  IdentityLayout (internal, locked)
IdentityFactory(options, nodeId, TimeProvider)  --NewIdentity()-->  Identity (value type)
Identity.ToString() / Identity.Parse(text, options)  <-->  text
```

- **Options and layout** (R7, R8): the options hold only a developer's choices; locking computes the
  layout once: the prefix's and separator's characters (the separator only with a prefix), the suffix's
  characters (what is left of `Length`), the whole bits the suffix holds in its alphabet
  (`floor(log2(base^n))`, at most 128), seconds or milliseconds, and the bits for time, node, counter
  and filler. Options that do not fit are refused with every problem in one message, the prefix and
  separator first (R9).
- **Suffix value** (R4), most significant first: `time | node | counter | filler`. Time first sorts
  by creation; the counter before the filler keeps one node's identities in order within a time unit;
  the filler is random spread, not a secret.
- **Writing and reading** (R2, R3): most significant character first, padded with the alphabet's
  first character, each alphabet's characters in ASCII order, so text sorts like the value. Crockford
  base 32 by 5-bit shifts, the others by division on `UInt128`. Reading upper-cases, forgives I, L
  and O in Crockford, refuses U, and refuses a value larger than the suffix's bits.
- **Time** (R5, R6): units since `Epoch` from a `TimeProvider`; refused before the epoch and past
  `Epoch + Lifetime`. The creation rate is per second; in milliseconds the counter holds the rate per
  millisecond. A factory keeps its last unit and counter under a lock; `max(now, last)` means a
  clock going backwards never reuses an earlier unit; a full counter waits (`SpinWait`) and writes
  the creation-rate overflow event once.
- **The value type** (R11): packed prefix (`uint`, 6 bits per character, first most significant, so
  packed prefixes compare like text), suffix (`UInt128`), one field for prefix length, suffix length
  and alphabet, and the separator. Equality and ordering ignore the separator. Creating allocates
  nothing, `ToString` only its string.

## 3. Not here

Storing or registering identities; Crockford's check symbol; identities longer than 128 bits;
resolving node ids from a host (examples only: Service Fabric in the tests, Kubernetes in the
README); publishing to nuget.org (#160, #161).
