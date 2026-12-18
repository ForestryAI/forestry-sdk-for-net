# Specification Quality Checklist: Forestry.StanForD.Forwarding, what lies at which landing

**Purpose**: Validate specification completeness and quality before proceeding to planning
**Created**: 2026-12-16
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] No implementation details (languages, frameworks, APIs)
- [x] Focused on user value and business needs
- [x] Written for non-technical stakeholders
- [x] All mandatory sections completed

## Requirement Completeness

- [x] No [NEEDS CLARIFICATION] markers remain
- [x] Requirements are testable and unambiguous
- [x] Success criteria are measurable
- [x] Success criteria are technology-agnostic (no implementation details)
- [x] All acceptance scenarios are defined
- [x] Edge cases are identified
- [x] Scope is clearly bounded
- [x] Dependencies and assumptions identified

## Feature Readiness

- [x] All functional requirements have clear acceptance criteria
- [x] User scenarios cover primary flows
- [x] Feature meets measurable outcomes defined in Success Criteria
- [x] No implementation details leak into specification

## Notes

- Rewritten 2026-12-17 around transport: the landing question first, trips last, an object's end added, and a
  section for what is not known (U1-U10). Unknowns are no markers: the spec says what to do until they are answered.
- Simplified 2026-12-17 after feedback: no `Load` metric, an end date or none, nullable numbers, product and delivery
  explained.
- P1-P4 decided and the questions F1-F6 (constitution C3) confirmed by the developer, 2026-12-17.
- The terms separate the product (a cutting instruction) from the assortment (tradable goods, which transport works
  with), after the developer's feedback 2026-12-17. "Product code" was used for a while and dropped the same day. What a
  delivery loses of its products is counted.
- Corrected 2026-12-17: what the assortment code means is documented in public sources, cited by title and page. The
  spec first called it a guess. It is now the example of reading StanForD where the schema says little.
- FR-022: the constitution amendment (3.1.0) was agreed by the developer, 2026-12-17.
- FR-021 changes spec 002's masking rules and the committed samples; the developer reviews them.
- Found while planning, 2026-12-17: start dates that are the document's own, and object keys that are always 1 (R40, R52).
- Added 2026-12-18: members keep StanForD's names with Swedish use in their documentation (P5), and policies for
  industry practice are a later feature (P6).
- All figures recounted 2026-12-17. The match of assortment codes (366 of 371) was counted on the original documents,
  outside the repository.
- Member names appear because they are the package's public vocabulary, as in specs 001-003.
- "From stump to receipt": only the seller's receipt is still unconfirmed (U10); no requirement rests on it.
