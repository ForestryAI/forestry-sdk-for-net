# Release History

## 1.0.0 (2026-12-11)

The release candidate made final, with no change to the code or its behaviour (#161).

### Other Changes
- README: the history of the prefix describes its first use in the forest industry without naming an organisation.
- Built with the .NET SDK 10.0.4xx.

## 1.0.0-rc.1 (2026-11-29)

The first release of Forestry.Raindrop, and its first on nuget.org: the unreleased 1.0.0-beta.3 renamed as a release candidate, with nothing else changed (#161).

### Breaking Changes
- `Profile`, `Profile.Create` and the static `Identity.NewIdentity(profile[, nodeId])` are replaced by `IdentityOptions` and `IdentityFactory` (spec 001, #162).
- `new Identity(string)` is replaced by `Identity.Parse(text, options)` and `Identity.TryParse`; text is read with the options it was made with (#162).
- `ToString("d")` and `ToString("s")` are removed: the separator is an option, and `ToString()` writes prefix, separator and suffix (#162).
- `Identity.Alphabet`, `MaxPrefixLength`, `MaxSuffixLength` and the lifetime overflow event are removed (#162).
- Suffixes are written most significant character first, and the counter comes before the random filler, so identities sort by creation as values and as text; time counts from an epoch instead of 1970 (#162).

### Features Added
- `IdentityOptions`: prefix, separator, alphabet, the whole identity's length, lifetime, creation rate per second, nodes and epoch; locked on first use; options that do not fit are refused with the arithmetic explained, the prefix and separator first; binds from configuration (#162).
- `IdentityFactory`: one per kind of identity and node, with a replaceable `TimeProvider`; waits when the creation rate is reached, never reuses a time unit when the clock goes back, refuses before the epoch and past the lifetime (#162).
- Four alphabets: Crockford base 32 (the default, reading I, L as 1 and O as 0), the full alphabet, digits only and letters only (#162, #163, #164).
- `Identity` compares and sorts (`CompareTo`, `<`, `>`), reads its node (`GetNode`); creating allocates nothing, `ToString` only its string (#162).
- README rewritten, with every example a test; ARCHITECTURE.md (#165).

## 1.0.0-beta.2 (Unreleased)

### Features Added
- `Node` options monitor example plus how an id can be resolved from Service Fabric

### Other Changes
- TODO about Kubernetes

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `Identity` code documentation along side more robust test cases is hopefully self-explanitory.
- End-users define a `Profile` to create instances of `Identity`

### Other Changes
- TODO about prefix and suffix policies rather than hard-coding logic (i.e. plug-in-play options)