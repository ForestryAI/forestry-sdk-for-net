# Why Forestry AI exists

Forestry AI makes the metrics from all of forestry's operational devices accessible for analysis. Devices measure
throughout the operation, from the forest to the receiving site, and each has its own way of describing what it measured.
Forestry AI turns those measurements into metrics that can be analysed together.

Some measurements follow a standard, as forest machines do with [StanForD](https://www.skogforsk.se/). Others have no
shared standard, only laws that say how measuring must be done. The goal is a **generic** big data structure for every
metric: built on the standard or the law behind it, and the same whichever device or company it comes from. A query
written once then works for every company, each on its own metrics.

Analysis is the focus. Sending metrics on to other systems, as [papiNet](https://www.papinet.org) documents, is a goal too,
but a secondary one.

## What is missing

Services exist that collect and report these metrics. Our view is that nothing **open** takes all of them, from production
through transport to accounting, into the big data resource a company has chosen.

*Accounting* is not a word we like, but it is the usual one in the industry. It covers the measurements that set the price
of the raw material, for example when timber is measured at a terminal or a mill, and the reporting of them. Here it never
means bookkeeping.

Parts exist. Open-source libraries such as [sf2010r](https://github.com/hbelbo/sf2010r) for R and
[stanford2010-py](https://github.com/n1c0la5-lab/stanford2010-py) for Python read StanForD documents so that a person can
analyse them. We have found none that goes on to big data: a steady flow of documents from many devices, turned into flat
records without duplicates, in a layout that analysis platforms can query directly.

That is the gap Forestry AI sets out to fill:

- **All operational metrics**, not one kind of document.
- **Any big data resource**, not one supplier's. Azure is the first, not the only one.

## What it covers

Forestry AI works with what was measured, not with the administration around it. Planning, creating contracts and sending
instructions to machines stay in the systems that do them today. A metric keeps its reference to the contract, so the two
can be put together.

Every metric can take the same steps, and each of them can be open source:

| Step | What happens | Harvesting today |
|---|---|---|
| **Refine** | Policies are applied to each metric while it is read: they validate it, complete it or leave it out | Works |
| **Store** | Metrics are kept in the company's own storage, by day and contract; copies are left out, and a missing contract is refused | Works, in Azure |
| **Correct** | A wrong value, such as the contract, is put right, and what it was before can still be seen | Not started |
| **Export** | Metrics are available as files in an open format | Works, as JSON Lines |
| **Analyse** | Metrics can be queried without preparing them again | Works, in Azure Data Explorer |
| **Integrate** | Metrics are sent as papiNet documents to those who use them in their own systems | Not started |

**Policies** are what make the first step adaptable. A policy is a small rule that sees every metric on its way to big
data. Some come ready-made, such as copying the contract, species and product onto each log, or reacting to a machine key
that does not follow the standard. A company can add its own, for example to check a value against its own limits or to
fill in something the device does not know.

Integration comes last on purpose: it starts from metrics that are already refined, stored and corrected, so what is sent
on and what is analysed are the same numbers.

## Why it is open

Statistics are only useful if they are trusted, and trust needs more than a standard. Even a well-used standard makes
promises that practice does not keep yet.

Take the identity of a stem. StanForD gives every machine a key that is meant to be unique in the whole world, and every
stem a key that is unique for its machine. Together they should point to one stem and no other. But the standard also
defines the machine's key as free text, so nothing enforces the promise, and we have met keys in real documents that do
not follow it. Whoever counts stems by those keys alone is trusting an assumption, probably without knowing it.

We found that by writing code against real documents, and anyone can read
[what we did about it](../sdk/stanford/Forestry.StanForD.Harvesting/README.md). That is why open source
matters here: it brings assumptions like this into the light, where others can question them, correct ours, and find the
next one. Closed systems make assumptions too, but nobody outside can see them.

## Who it is for

| Who | Asks | Answered by |
|---|---|---|
| **Forest sellers** | How much has been harvested on my contract? | Harvesting |
| **Production operators** | What did this week's harvest give, by product? | Harvesting |
| **Machine owners** | Are my machines working, and where? | Machine monitoring (StanForD's MOM documents), later |
| **Mills and terminals** | What did we receive, and how was it measured? | Measuring devices at the receiving site, later |

Mills and terminals deserve a special mention. Their measuring devices usually set the price of the raw material, which
makes them some of the most important devices in the whole operation. Yet as far as we know, what they measure has no
shared standard today. A standard for how those metrics look as big data could at least grow out of open-source work.

## What trying it means

Trying Forestry AI changes nothing in the systems a company already has: copy the documents, convert them, look at the
result. Take a fictive company with 5,000 harvesting documents, holding 135,000 m³:

| | Outsourcing | Trying it yourself |
|---|---|---|
| **What you pay for** | A service that receives and reports the production, at a fictive 0.50 kr per m³ | Storage in your own cloud |
| **Cost** | 67,500 kr | Less than 25 kr for the first year |
| **Time** | Agreements and integrations first | Minutes on a laptop, or a few hours to upload to the cloud |
| **What you get** | Reports, support, and someone else responsible | Every stem and log, ready for analysis |
| **What you do yourself** | Little | Run it, and analyse the result |

The two are not the same thing. Outsourcing buys a service with people behind it; trying it yourself shows what your own
data holds before you decide what is worth paying for. Nothing has to be replaced to find out.

The price per m³ is made up for the example. The rest is estimated from this repository's
[masked documents](../samples/stanford/README.md) and Azure's list prices in December 2026, without VAT. Querying the
result in a cloud service costs extra.

## Where it stands

Forestry AI is still a proof of concept, but the code has come far enough to show what will be possible in the near
future: the whole way from a harvester's document to a query that answers a question works, and the packages are release
candidates.

| Area | Status |
|---|---|
| **Production: harvesting** | Works: documents become stems and logs, ready for analysis in Azure Data Explorer |
| **Production: forwarding and quality** | Next |
| **Machine monitoring** | Later: how machines are operating, from MOM documents |
| **Transport** | Not started |
| **Accounting** (measurements that set the price) | Not started |
| **Integration** with papiNet documents | Not started, secondary |
| **Big data resources other than Azure** | Not started |

How the libraries work together is described in the [README](../README.md).
