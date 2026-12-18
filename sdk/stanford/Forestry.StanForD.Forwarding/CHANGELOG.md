# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `AddForwarding` reads StanForD Forwarding (`fpr`) documents into flat `PartialLoad` metrics: what was put at which
  landing, for which delivery and contract, with its volume under bark, trip and machine (StanForD spec 004, User
  Story 1).
- A load without an operator or load number, or a machine without a user id, fails, since StanForD requires them.
  `OperatorMissing`, `LoadNumberMissing` and `MachineUserIDMissing` in `ForwardingOptions` can warn or ignore instead.
- Not read yet, so these members are always `null` or empty: coordinates, weight, number of logs and bundles, density
  and estimation method. A volume of another category than under bark fails, unless `ForwardingOptions.Unmatched` is
  `Ignore`.
