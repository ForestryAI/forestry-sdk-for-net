# Samples

Runnable examples of what the Forestry SDK is for, kept apart from the packages under [`sdk/`](../sdk) and
their tests. Each sample builds against the packages in this repository (or, where it says so, the
published ones on nuget.org), and none of them is shipped.

| Sample | What it shows |
|---|---|
| [stanford](stanford/README.md) | Real-shaped StanForD documents (Harvesting, Forwarding, Harvesting quality control), masked so no device, actor, contract or place can be identified, and samples that turn the Harvesting ones into stem and log telemetries, written as JSON Lines, print what the Forwarding ones say lies at each landing, and upload both to Azure Blob Storage for ADX |

To run the Harvesting sample:

```powershell
dotnet run --project samples/stanford/harvesting/src -- --cap 100
```

To run the Forwarding sample:

```powershell
dotnet run --project samples/stanford/forwarding/src
```

The samples are built and tested in CI like the packages (`build-test`), so they stay in step with the
code.
