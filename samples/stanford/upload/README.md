# Loading many documents

A guide to loading many StanForD documents into Azure to try out analysis: create the resources, upload the masked
samples or your own documents as fast as one machine allows, query them, and delete everything afterwards, since a
cluster costs money every hour it runs. The upload sample itself is described in the
[samples README](../README.md#running-the-upload-sample).

## 1. Create the resources

One resource group holds everything, so it can be deleted in one step at the end. Sign in with `az login`, then:

```powershell
$group = 'forestry-trial'
$account = 'forestrytrial<unique>'   # 3-24 lower-case letters and digits, unique in Azure
az group create --name $group --location swedencentral
az storage account create --name $account --resource-group $group --sku Standard_LRS --kind StorageV2
az storage container create --name telemetries --account-name $account --auth-mode login

# writing blobs needs this role, even for the account's owner
$me = az ad signed-in-user show --query id --output tsv
$scope = az storage account show --name $account --resource-group $group --query id --output tsv
az role assignment create --assignee $me --role 'Storage Blob Data Contributor' --scope $scope
```

A role can take a few minutes to apply; until then an upload fails with `403 AuthorizationPermissionMismatch`.

For querying, create an Azure Data Explorer cluster and a database in the same resource group, in the portal or with
`az kusto` (a Dev/test SKU is enough to try things out), then run
[`Harvesting.kql`](../../../sdk/azure/Forestry.ADX.StanForD/kusto/Harvesting.kql) in the database, with the container's
URL in place of `https://account.blob.core.windows.net/telemetries` in the script. It creates the external tables over the blobs and the `UniqueStems()` and
`UniqueLogs()` functions ([Forestry.ADX.StanForD](../../../sdk/azure/Forestry.ADX.StanForD/README.md#counting-each-stem-and-log-once)).
Reading the blobs from a query needs the role Storage Blob Data Reader for whoever asks.

## 2. Know what waits: scopes

Each document belongs to a **scope**: its contract and its machine (the machine user id). Every scope has a manifest
listing the stems already stored, so a document sent twice is not stored twice. A document holds its scope's manifest
from its first stem until it is saved, so:

- **Documents of different scopes** upload side by side, never waiting for each other.
- **Documents of one scope** upload one after the other. In one process, the client lines them up in the order they
  came, with no time limit. Sending them oldest first keeps the manifests in the order the machine wrote them.

Machines send a scope's documents about an hour apart
([how often machines send documents](../README.md#how-often-machines-send-documents)), so in normal running nothing
waits. Loading months of documents at once is different: a scope's documents now come back to back, and they wait
for each other.

## 3. Upload

```powershell
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
dotnet run --project samples/stanford/upload/src -- --container https://$account.blob.core.windows.net/telemetries --count 1000 --parallel 8
```

The sample reads every document's scope and creation time, sends them oldest first, and with `--parallel <n>` uploads
up to `n` documents at a time from one client. Documents of different contracts go at once; documents of one contract
and machine line up. In your own code, the same is a `Parallel.ForEachAsync` over the files with one `UploadAsync` per
document ([Forestry.ADX](../../../sdk/azure/Forestry.ADX/README.md#uploads-at-the-same-time)).

**Use one process**, or **split by contract**. Several processes are safe when each owns whole contracts, for example
with `--contract`:

```powershell
dotnet run --project samples/stanford/upload/src -- --container <url> --contract 03687424 --parallel 4
dotnet run --project samples/stanford/upload/src -- --container <url> --contract 03700739 --parallel 4
```

Two processes uploading the same contract at once compete for its manifests: one waits, retrying, and after
`MaxManifestWait` (30 s) fails with a `TimeoutException` saying another process held the manifest. Nothing is stored
twice or lost; run the failed document again.

Each document's output ends with its timings, in milliseconds, for example:

```text
  Timings: 1830 ms in all; document wait 0, identification contention 0, identification load 95, metric serialization 410, metric uploads 920, metric commit 160, identification save 210, identification release 35
```

- **Document wait** large, the rest small: the document waited behind others of its contract and machine. Nothing is
  slow; more `--parallel` does not help one scope, more contracts at once do.
- **Identification contention**: another process is uploading the same contract. Split the processes by contract.
- **Metric uploads and commit**: Blob Storage and the network. A storage account in the same region as you helps.
- **Identification load and save** growing with each document: the scope's manifest grows with every stem stored, and
  is read and saved whole per document.

The phases are described in [Forestry.ADX's README](../../../sdk/azure/Forestry.ADX/README.md#where-an-uploads-time-goes).

## 4. Query

Once uploaded, the blobs can be queried at once through the external tables; nothing is ingested:

```kusto
UniqueStems()
| summarize Stems = count() by Contract, SpeciesGroupName
```

## 5. Delete everything

```powershell
az group delete --name $group --yes --no-wait
```

This deletes the cluster, the storage account and every blob and manifest in it.
