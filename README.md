# Purchase Order Recognition for SAP Business One

A Blazor WebAssembly application that lets SAP Business One users upload customer purchase orders (PDF), follow each document through recognition, and validate low-confidence matches against live SAP data before a sales order is created.

This repository is linked to the BPP Level 6 Advanced Programming report *Purchase Order Recognition for SAP Business One: Design, Implementation and Critical Appraisal*.

> **Redaction notice:** the `SharedRPC` and `SharedRPC.Common` libraries have been removed from this repository because they contain details of other organisational projects that cannot be disclosed. The models and classes used for the document recognition calls are shown in Appendix D of the report.

---

## The problem

Users currently read each purchase order and re-enter the customer, addresses, delivery date, currency and line items into SAP by hand. A typical order takes 8–15 minutes to key in, and 1–4% of fields contain typing errors. A separate back end sends each file to Amazon Textract and scores every extracted value against SAP data. This application is the user interface to that process.

## Features

- Upload several PDFs at once, rejecting wrong file types, oversize files and duplicates
- Up to three uploads run in parallel by default; failed uploads can be retried
- Document lists by status (in progress, requires validation, failed, complete, abandoned) with live badge counts
- Server-side paging, sorting and search (25 rows per page)
- Validation screen with the original PDF beside the extracted fields; low-confidence fields are highlighted
- Customer, address, currency and item pickers backed by live SAP data
- Approve (with missing-data and totals checks) or reject with a reason; the rejecting SAP user is recorded
- Retry failed documents and reopen rejected ones

## Solution structure

| Project | Purpose |
|---|---|
| `StratusDocRecognition.Client` | Blazor WebAssembly front end (Telerik UI for Blazor) |
| `StratusDocRecognition.Server` | ASP.NET Core host and REST API; the only component that talks to back-end services (backend-for-frontend) |
| `StratusDocRecognition.Tests` | xUnit test suite (28 tests) |
| `SharedRPC.Common` | *Redacted*: shared models |
| `SharedRPC` | *Redacted*: on-premise connector that runs beside SAP |

The architecture diagram is in [`/docs/architecture.drawio`](docs/architecture.drawio) (open at [app.diagrams.net](https://app.diagrams.net)).

## How the code meets the assessment requirements

| Requirement | Where to look |
|---|---|
| **Input and output** | Upload page (Telerik FileSelect, validation, `SemaphoreSlim` limiting parallel uploads); status grids; validation editor with PDF viewer |
| **Error handling** | Server exception filter mapping service exceptions to HTTP status codes; client API base class converting failures into a single exception type |
| **Data structures** | `HashSet` for changed/invalid fields, `Dictionary` caches for SAP items and prices, `PagedResult<T>`, records and enums for price status |
| **Data retrieval** | Paged grid reads with cancellation of stale requests; batched SAP lookups; PDF fetched only when shown |
| **Testing** | `StratusDocRecognition.Tests`, covering client error conversion, the exception filter and the document service contract |

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 (17.8 or later) or `dotnet` CLI
- A **Telerik UI for Blazor** licence (commercial). Telerik packages come from Telerik's private NuGet feed, which needs your own credentials. No licence key is included in this repository.

## Configuration

Settings live in `StratusDocRecognition.Server/appsettings.json`. Secrets are **not** committed; set them with user secrets:

```bash
cd StratusDocRecognition.Server
dotnet user-secrets set "[SECTION:KEY]" "[VALUE]"
```

| Setting | Purpose |
|---|---|
| `[e.g. Upload:MaxParallelUploads]` | Maximum concurrent uploads (default 3) |
| `[e.g. Upload:MaxFileSizeMb]` | Maximum file size |
| `[e.g. Connector:...]` | Connector address and secret (only needed with the real connector) |

## Running the application

```bash
dotnet restore
dotnet run --project StratusDocRecognition.Server
```

Then browse to the URL shown in the console.

By default the document service uses **sample data** (`SampleDocumentRecognitionClient`), built from the sample JSON and PDF files supplied with the specification and linked by document identifier. The real WebSync client is being developed separately; swapping it in is a one-line change in `Program.cs`:

```csharp
builder.Services.AddSingleton<IDocumentRecognitionService, SampleDocumentRecognitionClient>();
```

## Running without the redacted libraries

[Describe what works without `SharedRPC` / `SharedRPC.Common`, for example: "The client, server and tests build and run using the sample implementations; SAP lookups use `SampleSapLookupService`." If the solution does not build without them, say so here and explain which projects can be reviewed as source only.]

## Running the tests

```bash
dotnet test
```

| Test class | Tests | Covers |
|---|---|---|
| `DocumentApiClientTests` | 6 | Client error conversion via a stub HTTP handler |
| `DocumentRecognitionExceptionFilterTests` | 4 | Exception-to-status mapping, credential message, handled flag |
| `SampleDocumentRecognitionClientTests` | 18 | Paging, sorting, search, file/history/validation retrieval, approve and reject rules |

## Known limitations

- The WebSync document client is not yet delivered, so behaviour against the live document service is unproven.
- The validation editor is large (924 lines) and its totals, scoring and pricing rules are not yet unit tested; extracting them is the next planned step.
- Telerik version used (15.2.0) differs from the specification (11.1.1).
