# forestry-sdk-for-net

[![ci](https://github.com/ForestryAI/forestry-sdk-for-net/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/ForestryAI/forestry-sdk-for-net/actions/workflows/ci.yml)

Forestry SDK for .NET turns telemetries from forestry devices, starting with StanForD Harvesting
documents, into big data ready collections. The end game is observability that opens up insights
into forestry operations.

**Why it exists:** as far as we know, nothing open takes all of forestry's operational metrics into the big data resource
a company has chosen. [doc/Purpose.md](doc/Purpose.md) explains the gap, why this is open, and what trying it means.

**Phase:** release candidates, on the way to 1.0.0 · **Status:** StanForD Harvesting and Forwarding documents become flat
telemetries, uploaded to Azure Blob Storage for Azure Data Explorer. The packages are on
[nuget.org](#packages); other documents and big data resources come later.

## Purpose

### Telemetry, monitoring and observability

Forestry devices (harvesters, forwarders, scales at terminals and mills, ...) are the only sources
this SDK targets. Three terms describe what happens to what they send:

- **Telemetry** is the information a system emits. The word means measuring at a distance (Greek
  *tele*, distant, and *metron*, measure) and comes from the space industry, where measurements such
  as temperature and position were sent back to the ground. It imposes no structure or
  representation: each device emits its telemetries in its own format, such as StanForD Harvesting
  as one large XML document. In this SDK, one flat record is *a telemetry*; many are
  *telemetries*.
- **Monitoring** is the practice of collecting and analyzing that information. Part of it is this
  SDK's pipeline: it flattens telemetries from a device's format into big data ready collections and
  transmits them to a big data resource.
- **Observability** is the ability to understand a system through that information. Here it is the
  AI step: a natural language intention is translated into a query against the big data resource,
  and the answer comes back in a form a human understands.

The end game is observability that opens up insights. For now, telemetries are not split into
kinds (as some monitoring products split events, metrics, traces and exceptions); that may come
later. The SDK's own signals, such as exceptions and metrics from the pipeline, are called
**diagnostics**, so *telemetry* and *monitoring* always mean the forestry devices.

### Big data

The purpose of the Forestry SDK for .NET is to transform StanForD information and other metrics (e.g.
grading at terminals and mills), with their relationships to other industry entities (e.g. contract
chains), into big data friendly structures. Metrics from devices, including production machines, are
historical constants (unless they fail validation) and central to aggregations. Dimensions,
relationships and partitions are usually filters, and may need corrections **before** ingestion into
big data systems.

Big data provides:

- fast aggregations and analysis
- compression, i.e. storage friendly
- vectorization, i.e. operations on batches of values, which is CPU friendly
- partition pruning, where whole folders are skipped by the path, such as month and contract
- statistics, with min/max values per row group or extent that skip blocks inside files
- queries built around metrics: sums, averages and counts over time and groups

These advantages require that dimensions and relationships are flattened together with the metrics,
without nested structures.

Device telemetries can be complex, like StanForD in XML. Ingestion into big data resources is the
first part, monitoring: flattening complex telemetries into big data ready collections. Natural
language (NL) intentions as queries against big data resources is the second part, observability:
making reporting as simple as a personal chat. This SDK covers the first part.

## Scandinavian StanForD

StanForD is primarily operative metrics or instructions for production (e.g. price and bucking
instructions). Secondarily, both are mixed with commercial references, e.g. products, and dimensions,
e.g. machine manufacturer. StanForD metrics are big data ready, if transformed correctly, because of:

- **Granularity**: every stem and every log is measured at the stump
- **Volume**: documents come daily from every machine
- **Identity**: the machine key plus running stem and log keys make each telemetry unique
- **Relationships**: each stem refers to its contract, product and species, which are the dimensions
  described under [Purpose](#purpose)

Harvesting in Scandinavia is CTL (cut-to-length): a harvester processes a stem into separate logs at
the stump, and StanForD can record both tree-level and log-level measurements. The picture outside
Scandinavia is mixed: some countries have documented operational use, while others have machines that
can support StanForD but little evidence of broad use.

| Region | Usage |
| :--- | :--- |
| Sweden | Skogforsk reported in a 2020 article that about 80% of Swedish harvesters used StanForD 2010. A later Skogforsk article says "the vast majority" of Swedish harvesters report production in StanForD 2010, without a newer percentage. |
| Norway | No reliable, published national percentage could be found. |
| Finland | Strong adoption. A research paper reports that approximately 90% of operational harvesters use StanForD. Finland was also involved in developing StanForD 2010 through Metsäteho. |
| Central Europe | Germany had StanForD 2010 machines in operation by 2015, while a recent research paper says Classic remained more widespread in Germany and that multiple 2010 versions are in use. Bavaria's guidance describes using 2010-compatible data exchange for harvester instructions and reports. In Latvian State Forests about 52% supported StanForD 2010, but most of those weren't using it or didn't have it installed. Mostly at the research level in Portugal, Italy, Ireland and Poland. |
| North America | StanForD is used in at least some operations, but evidence points to uneven, regional adoption rather than universal use. A Quebec study reports companies using harvester production files, including `.hpr` (Harvesting, 2010) and `.pri` (Harvesting, Classic), for weekly volume accounting; an eastern Canada study analyzed StanForD 2010 `.hpr` data. CTL harvesting is established in parts of eastern Canada and the northeastern and Lake States regions, while other regions and systems differ. |
| South America | StanForD 2010 is described and used as a machine-data standard in Portuguese-language forestry material, but not enough to establish how widespread it is in South America. Manufacturer presence or machine compatibility alone would not prove operational adoption. |

Globally, the forest industry may have no other standard that captures metrics with relationships and
dimensions like StanForD does in Scandinavia. That doesn't mean other regions lack big data needs, only
that this SDK starts with StanForD.

## Big data shape

A flat columnar layout without nested structures is the shape for broad data-lake compatibility. The
dominant format is [Apache Parquet](https://parquet.apache.org/), supported by these big data resources:

| Resource | How it uses Parquet |
| :--- | :--- |
| Azure Synapse Analytics – serverless SQL pool | Queries Parquet files in a data lake directly with T-SQL |
| Microsoft Fabric – Lakehouse / SQL analytics endpoint | Uses Delta Lake tables, which store data in Parquet files |
| Azure Data Explorer (ADX) | Queries Parquet in Azure Storage as external tables with Kusto |
| Databricks | Reads and writes Parquet directly; Delta Lake tables are Parquet-based |
| Amazon Athena | Serverless SQL queries over Parquet in S3 |
| Amazon Redshift Spectrum | Queries external Parquet data in S3 |
| Google BigQuery | Can load Parquet or query it through external tables, including in Cloud Storage |
| Trino / Presto | Distributed SQL engines commonly used to query Parquet in object storage |
| Apache Spark | A common batch and streaming engine for Parquet data |

The list is not exhaustive, but shows a good number of resources that support Parquet.

Telemetries written by this SDK follow these conventions:

- **Values**: primitives and simple structs (`Guid`, `DateTimeOffset`) only
- **Dimensions copied, not joined**: contract, species and product are copied onto every Stem and Log
  telemetry, so queries never join. Columnar compression keeps the repetition cheap
- **Partitions**: telemetries are partitioned by month and contract, e.g. `/{year}/{month}/harvesting/{contract}/`,
  which enables partition pruning. The keys come from each telemetry, not from the document, so one document
  can land in several partitions, and partition paths and file names must allow their composite keys
  (date, contract, etc.) to vary
- **One telemetry type per file**: Stem and Log telemetries go to separate files, not mixed; the client's
  observer collects them that way for external tables
- **Collections, not documents**: files are written from collections of telemetries, as described under
  [Big data clients](#big-data-clients)

StanForD metrics as Parquet is the long-term goal. Until then, [JSON Lines](https://jsonlines.org/)
speeds up short-term development. Several big data resources support JSON Lines as external tables,
and it suits a first format because:

- it is one flat JSON object per line, with no header or footer
- built-in .NET writes it forward to a stream (`System.Text.Json`) and compresses it as a stream
  (`GZipStream` in `System.IO.Compression`)

The tradeoff is slower queries and bigger files.

## Big data clients

The separate libraries in this SDK come together in big data **clients**. A client communicates with
one resource, local or remote, and carries that resource's own options: location, credentials,
security. Clients are named after the platform that analyses their telemetries, not the storage the
files land in: [Forestry.ADX](sdk/azure/Forestry.ADX/README.md) is the Azure Data Explorer client, though its files go
to Azure Blob Storage, because ADX's analysis design decides its collections and partitions. It is the only client
so far; the [Harvesting sample](samples/README.md) writes local JSON Lines files without one.

Whatever the resource, every StanForD client does the same work:

- **Input.** The client takes in what to ingest: usually a single document, but possibly several, as
  its configuration decides.
- **Deserialization, per telemetry.** The client hands each document to `Forestry.Serialization`, which reads
  it through a format package (`Forestry.Serialization.Xml`, built on `Forestry.Xml`) while deserialization
  policies flatten it into self-contained telemetries: identification, conditional mapping, dimensions.
  Deserialization is mandatory: its telemetries are what get collected and sent.
- **Collecting, per collection.** The client observes the deserialization
  ([Observing a deserialization](sdk/serialization/Forestry.Serialization/README.md#observing-a-deserialization),
  #141): its observer gathers telemetries into collections, e.g. one telemetry type and one partition per
  collection, writes them in the client's format (JSON Lines, later Parquet), and seals them when the
  document has been read completely. This happens in the client, before the pipeline, as do partition
  folders and file names (#147). Forestry.Serialization defines no collections.
- **Pipeline, per call.** Each sealed collection goes to the resource in an HTTP call through a client
  pipeline: [System.ClientModel](https://www.nuget.org/packages/System.ClientModel)'s, with
  [Forestry.Core](sdk/core/Forestry.Core/README.md)'s defaults. Pipeline policies handle what concerns one
  call: headers, retries, and later diagnostics.

There is no one-to-one mapping from a document to a file. Stem and Log telemetries go to separate
collections, and a document is not limited to one contract, so one document can produce collections in
several partitions. A collection ends on size, where compaction matters for the format, as with Parquet, or
with its document. Whether the end of the input seals the last collections, and when collections are sent,
is the client's configuration,
chosen for its resource: for Azure Data Explorer, for example, appending and compacting locally before
sending is easier than appending to Parquet already in blob storage. Replaying documents that were
already ingested needs a feature of its own.

Deserialization and the pipeline are kept apart on purpose. Deserialization policies run for every
value and must stay fast, with no allocation. Pipeline policies run once per call, or on every try, and
may wait, retry or call out.

Deserialization policies and pipeline policies are registered through the client's options. Each
library plugs itself in with defaults that can be adjusted:

- `Forestry.StanForD.Harvesting` adds Harvesting deserialization policies, and pipeline policies where a
  call needs them.

So every StanForD client shares common options (deserialization policies, format, common pipeline policies)
and adds its resource's options, including how it takes in documents and how it collects, seals and
sends telemetries.

Querying the files happens outside this SDK.

## Where the SDK stands

- **Done**: StanForD Harvesting documents read forward-only, flattened into Stem and Log telemetries, identified so
  that a copy of a stem is not stored twice, written as JSON Lines, and uploaded to Azure Blob Storage, where a real
  Azure Data Explorer cluster has queried them. Masked, real-shaped documents to try it with are in
  [`samples/`](samples/README.md). StanForD Forwarding documents go the same way, as what was put at which landing.
  Every package on that path is a release candidate on nuget.org.
- **Next**: tracing stems and logs to the file they came from
  ([#239](https://github.com/ForestryAI/forestry-sdk-for-net/issues/239)), then StanForD's quality documents.
- **Later**: machine monitoring (StanForD's MOM documents); identifying machines as papiNet does
  (`Forestry.PapiNet.Measuring`); clients for other big data resources; a UTF-8 Parquet writer (`Forestry.Parquet`).

## Packages

The version is the latest on nuget.org. A version ending in `-rc` is a release candidate: complete enough to try, though
its API can still change before 1.0.0.

In the order of the path from a StanForD document to big data files:

| Package | Path | Purpose | Version |
|---|---|---|---|
| [Forestry.Xml](sdk/xml/Forestry.Xml/README.md) | `sdk/xml` | Forward-only UTF-8 XML reader over byte sequences, with no allocation per value. | [![Forestry.Xml on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Xml?label=)](https://www.nuget.org/packages/Forestry.Xml) |
| [Forestry.Serialization](sdk/serialization/Forestry.Serialization/README.md) | `sdk/serialization` | Flattens large documents into telemetries through type definitions and policies, without loading them fully into memory. | [![Forestry.Serialization on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Serialization?label=)](https://www.nuget.org/packages/Forestry.Serialization) |
| [Forestry.Serialization.Xml](sdk/serialization/Forestry.Serialization.Xml/README.md) | `sdk/serialization` | XML format for Forestry.Serialization, built on Forestry.Xml. | [![Forestry.Serialization.Xml on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Serialization.Xml?label=)](https://www.nuget.org/packages/Forestry.Serialization.Xml) |
| [Forestry.Serialization.JsonLines](sdk/serialization/Forestry.Serialization.JsonLines/README.md) | `sdk/serialization` | [JSON Lines](https://jsonlines.org/) format for Forestry.Serialization: writes each telemetry as one line. | [![Forestry.Serialization.JsonLines on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Serialization.JsonLines?label=)](https://www.nuget.org/packages/Forestry.Serialization.JsonLines) |
| [Forestry.StanForD](sdk/stanford/Forestry.StanForD/README.md) | `sdk/stanford` | What [StanForD](https://www.skogforsk.se/)'s production messages share: the machine, the common definitions and their policies. | [![Forestry.StanForD on nuget.org](https://img.shields.io/nuget/vpre/Forestry.StanForD?label=)](https://www.nuget.org/packages/Forestry.StanForD) |
| [Forestry.StanForD.Harvesting](sdk/stanford/Forestry.StanForD.Harvesting/README.md) | `sdk/stanford` | Harvesting documents (`.hpr`) as Stem and Log telemetries. | [![Forestry.StanForD.Harvesting on nuget.org](https://img.shields.io/nuget/vpre/Forestry.StanForD.Harvesting?label=)](https://www.nuget.org/packages/Forestry.StanForD.Harvesting) |
| [Forestry.StanForD.Forwarding](sdk/stanford/Forestry.StanForD.Forwarding/README.md) | `sdk/stanford` | Forwarding documents (`.fpr`) as what was put at which landing. | [![Forestry.StanForD.Forwarding on nuget.org](https://img.shields.io/nuget/vpre/Forestry.StanForD.Forwarding?label=)](https://www.nuget.org/packages/Forestry.StanForD.Forwarding) |
| [Forestry.Core](sdk/core/Forestry.Core/README.md) | `sdk/core` | Forestry-specific pieces on top of System.ClientModel's client pipeline: defaults, a retry policy with jitter and a maximum delay, a pipeline policy from a delegate. | [![Forestry.Core on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Core?label=)](https://www.nuget.org/packages/Forestry.Core) |
| [Forestry.ADX](sdk/azure/Forestry.ADX/README.md) | `sdk/azure` | [Azure Data Explorer](https://learn.microsoft.com/en-us/azure/data-explorer/data-explorer-overview) client: collects telemetries into partitions and sends them to Azure Blob Storage for ADX. | [![Forestry.ADX on nuget.org](https://img.shields.io/nuget/vpre/Forestry.ADX?label=)](https://www.nuget.org/packages/Forestry.ADX) |
| [Forestry.ADX.StanForD](sdk/azure/Forestry.ADX.StanForD/README.md) | `sdk/azure` | Uploads StanForD documents with Forestry.ADX: presets for partitions, blob names and sizes, for Harvesting and Forwarding. | [![Forestry.ADX.StanForD on nuget.org](https://img.shields.io/nuget/vpre/Forestry.ADX.StanForD?label=)](https://www.nuget.org/packages/Forestry.ADX.StanForD) |

Outside that path:

| Package | Path | Purpose | Version |
|---|---|---|---|
| [Forestry.Raindrop](sdk/raindrop/Forestry.Raindrop/README.md) | `sdk/raindrop` | Dependency-free unique identity generation, inspired by Twitter Snowflake. | [![Forestry.Raindrop on nuget.org](https://img.shields.io/nuget/vpre/Forestry.Raindrop?label=)](https://www.nuget.org/packages/Forestry.Raindrop) |
| [Forestry.Parquet](sdk/parquet/Forestry.Parquet/README.md) | `sdk/parquet` | Forward-only UTF-8 Parquet writer for flat telemetries. | Not started |
| [Forestry.PapiNet](sdk/papinet/README.md) | `sdk/papinet` | Types for [papiNet](https://www.papinet.org), the forest supply chain's open message standard; identifying measuring machines (Forestry.PapiNet.Measuring) is planned. | Early scaffolding, not published |

### Installing

To upload Harvesting or Forwarding documents for Azure Data Explorer, one package brings the rest with it:

```bash
dotnet add package Forestry.ADX.StanForD --prerelease
```

`--prerelease` is needed while a package is a release candidate; Forestry.Raindrop is released and does not need it.

Every release is also on this repository's
[GitHub releases](https://github.com/ForestryAI/forestry-sdk-for-net/releases), with its notes.
[doc/dev/Pipelines.md](doc/dev/Pipelines.md#releasing-a-package) describes how packages are released.

## Building

Every package is its own MSBuild SDK-style project with a matching `.slnx`. Shared build,
packaging, and versioning behavior is centralized under [`eng/`](eng) and pulled in via
`Directory.Build.props`; [eng/README.md](eng/README.md) maps which layer (package, root, `eng/`,
`.github/`) owns each CI/CD purpose. See [doc/README.md](doc/README.md) and [doc/dev/Building.md](doc/dev/Building.md)
for how properties, artifacts, and package versions are wired together,
[doc/dev/Pipelines.md](doc/dev/Pipelines.md) for CI, and
[doc/dev/Troubleshooting.md](doc/dev/Troubleshooting.md) for local environment issues that aren't
about the SDK's own code.

```bash
dotnet build sdk/<package>/<Project>/<Project>.slnx
dotnet test sdk/<package>/<Project>/<Project>.slnx
```

## Contributing

This SDK is under active, early development — expect breaking changes between release candidates, until 1.0.0.
Each package keeps its own `CHANGELOG.md`; update it alongside any change to public API surface.

## License

MIT licensed — see [LICENSE](LICENSE). Some packages adapt design patterns and, in places,
specific code from Microsoft's open-source .NET runtime; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for attribution.
