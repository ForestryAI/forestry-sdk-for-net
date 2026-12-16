# Why Forestry AI exists

Forestry AI makes the operational statistics of forestry accessible: what was produced, what was transported and what
was accounted for.

Forest machines already measure this. A harvester records every stem it fells and every log it cuts, with species,
product, length, diameter, volume and contract. The measurements exist from the moment the tree is cut. Getting from
them to an answer is the hard part.

## What is missing

Our view is that nothing available today takes all of forestry's operational metrics, from production through transport
to accounting, into the big data resource a company has chosen.

Parts exist. Open-source libraries such as [sf2010r](https://github.com/hbelbo/sf2010r) for R and
[stanford2010-py](https://github.com/n1c0la5-lab/stanford2010-py) for Python read documents in
[StanForD](https://www.skogforsk.se/), the standard forest machines share, so that a person can analyse them. We have
found none that goes on to big data: a steady flow of documents from many machines, turned into flat records without
duplicates, in a layout that analysis platforms can query directly.

That is the gap Forestry AI sets out to fill:

- **All operational metrics**, not one kind of document.
- **Any big data resource**, not one supplier's. Azure is the first, not the only one.

## Why it is open

Statistics are only useful if they are trusted. Sellers, operators and machine owners make decisions on these, so
nobody should have to take them on faith. The code is open so that anyone can check how a measurement in the forest
becomes a number in a report: what is read, what is left out, and how a stem is counted only once.

## Who it is for

| Who | Asks | Answered by |
|---|---|---|
| **Forest sellers** | How much has been harvested on my contract? | Harvesting |
| **Production operators** | What did this week's harvest give, by product? | Harvesting |
| **Machine owners** | Are my machines working, and where? | Machine monitoring (StanForD's MOM documents), later |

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

Forestry AI is a proof of concept.

| Area | Status |
|---|---|
| **Production: harvesting** | Works: documents become stems and logs, ready for analysis in Azure Data Explorer |
| **Production: forwarding and quality** | Next |
| **Machine monitoring** | Later: how machines are operating, from MOM documents |
| **Transport** | Not started |
| **Accounting** | Not started |
| **Big data resources other than Azure** | Not started |

How the libraries work together is described in the [README](../README.md).
