# PapiNet

[PapiNet](https://www.papinet.org) defines a standard for communicating business agreements
between parties. [PapiNet](https://github.com/papinet) offers no official .NET support, only
YAML HTTP guidelines, so this package provides the missing typed .NET model.

## Identifying machines

Planned as `Forestry.PapiNet.Measuring`. A papiNet message names the harvester that measured with one or more
`MeasuringUnitIdentifier`s, each of one type:

| Type | Set by |
|---|---|
| `MachineID` | the machine itself, e.g. a GUID, whoever owns it |
| `AssignedByMachineOwnerID` | the machine's owner |
| `AssignedByAgencyID` | an agency, named beside it, e.g. `SDC` in Sweden or `SD` in Norway |
| `LicencePlateNumber` | an authority |

From papiNet's V2R31 data dictionary. papiNet's
[use case 05](https://papinet.org/user-groups/forest-wood-supply-bioproducts/use-cases) shows how StanForD
documents become papiNet messages.

## Status

Not started beyond an initial `Contract` scaffold (`ContractType`, `ContractHeader`) — no
serialization, validation, or PapiNet document mapping yet. Likely to build on
[Forestry.Serialization](../serialization/Forestry.Serialization/README.md) once that package's
XML reading is stable, rather than duplicating streaming/parsing logic here.
