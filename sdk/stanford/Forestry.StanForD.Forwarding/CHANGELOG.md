# Release History

## 1.0.0-rc.2 (Unreleased)

### Breaking Changes
- **`Id` on `PartialLoad` and `ObjectEnd`, `MetricIdentification` and `ForwardingOptions.MetricIdentification` are
  removed** (StanForD spec 005). Every other member has the same values. Remove copies of a partial load by
  `MachineKey`, `LoadKey` and `PartialLoadKey`, and of an object end by `MachineKey`, `ObjectKey` and the contract number.
- Upgrade Forestry.StanForD, Forestry.StanForD.Harvesting, Forestry.StanForD.Forwarding and Forestry.ADX.StanForD
  together: an older one calls what is removed here.

## 1.0.0-rc.1 (2026-12-22)

The first release, on nuget.org.

### Features Added
- `AddForwarding` reads StanForD Forwarding (`fpr`) documents into flat `PartialLoad` metrics: what was put at which
  landing, for which delivery and contract, with its volume under bark, trip and machine (StanForD spec 004, User
  Story 1).
- `ObjectEnd`: forwarding on an object has ended, one per object with an end date and none without, also from a document
  without loads. Remove copies by `Id` and contract number together (User Story 3).
- Each partial load carries its trip. `DistanceFromLastUnloading` is the trip's: count it once per machine and load key,
  as its documentation shows (User Story 5).
- A load without an operator or load number, or a machine without a user id, fails, since StanForD requires them.
  `OperatorMissing`, `LoadNumberMissing` and `MachineUserIDMissing` in `ForwardingOptions` can warn or ignore instead.
- Every category of volume, weight and number of items StanForD defines has a member of its own. One it does not define
  fails, or is ignored with `ForwardingOptions.Unmatched` (User Story 2).
- A landing's coordinates are signed, negative south and west. A landing without both has none.
- A missing number is `null`, never 0, and a missing text is empty, in JSON Lines too. An empty element counts as
  missing; an empty or missing key or time that StanForD requires fails, naming it.
