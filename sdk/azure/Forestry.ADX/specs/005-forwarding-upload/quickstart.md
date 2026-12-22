# Quickstart: Upload Forwarding documents

## Automated

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

Expected: all pass. Tests over all 217 documents are skipped where only the 6 committed ones exist, as in CI.

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/test/Forestry.ADX.StanForD.Tests.csproj -s sdk/azure/Forestry.ADX.StanForD/test/Performance.runsettings
```

Expected: ten times the loads need no more memory than their manifest (SC-002).

## By hand, on a real cluster (SC-003)

Prerequisites as spec 003's quickstart: an empty container, Storage Blob Data Contributor, `az login`.

1. Upload every masked document:

   ```powershell
   dotnet run --project samples/stanford/upload/src -- --container <url> --message forwarding --count 217
   ```

2. Run the commands of `kusto/Forwarding.kql`, with the container's URL.
3. Count:

   | Query | Expected |
   |---|---|
   | `external_table("PartialLoads") \| count` | 371 |
   | `UniquePartialLoads() \| count` | 371 |
   | `UniqueObjectEnds() \| count` | 5 |

4. Long keys: `UniquePartialLoads() | where LoadKey == 202602240909555404 | count` gives at least 1, so no digit is lost.
