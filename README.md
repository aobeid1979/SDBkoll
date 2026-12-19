# SDBkoll

[![CI](https://github.com/aobeid1979/SDBkoll/actions/workflows/ci.yml/badge.svg)](https://github.com/aobeid1979/SDBkoll/actions/workflows/ci.yml)
[![License: AGPL v3](https://img.shields.io/badge/License-AGPL_v3-blue.svg)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Version](https://img.shields.io/badge/version-0.7.0-informational)

**Chemical inventory and safety data sheets for small workshops in Sweden. Upload the PDF and the inventory fills itself in.**

*SDB* stands for *säkerhetsdatablad* (safety data sheet).

> **På svenska:** SDBkoll är en webbtjänst för småföretag som hanterar kemikalier, till exempel bilverkstäder
> och CNC-verkstäder. Ladda upp leverantörens säkerhetsdatablad (PDF) så fylls kemikalieförteckningen i
> automatiskt. Tjänsten visar vilka datablad som saknas eller är för gamla, kontrollerar piktogrammen mot
> H-fraserna (CLP) och skriver ut en färdig kemikalieförteckning som Excel eller PDF.

---

## The problem

Every Swedish workplace that uses hazardous chemical products must:

- keep a **chemical inventory** (*kemikalieförteckning*) with each product's hazards and where it is used,
- have the supplier's **safety data sheet** for every hazardous product, and keep it up to date,
- **assess the risks** and decide protective measures (Arbetsmiljöverket, *AFS 2023:10 Risker i arbetsmiljön*).

Large companies buy dedicated systems for this. Small workshops (car repair, CNC machining, paint shops,
cleaning companies) usually have a folder of PDF files and a spreadsheet that nobody has updated for years.
At an inspection they cannot show which data sheets are missing or out of date.

## The solution

SDBkoll keeps everything in one place and does the tedious part for the user:

1. **Upload the safety data sheet (PDF).** SDBkoll reads it and fills in the product name, supplier,
   hazard statements (H-phrases), pictograms, revision date and language.
2. **Check and save.** The user confirms the suggestion; SDBkoll checks the pictograms against the
   H-phrases with the CLP rules and warns about mistakes.
3. **See what needs attention.** The overview shows products with a missing data sheet or one that is
   older than the company's review age, with a link to each.
4. **Print the inventory.** Export a ready *kemikalieförteckning* to Excel or PDF, for the whole
   company or per room.

## Features (version 0.7.0)

| Area | What it does |
|------|--------------|
| **PDF reading** | Extracts name, supplier, H-phrases (from section 2 only), pictograms, revision date and language from Swedish and English data sheets, with rule-based parsing and limits for untrusted files. |
| **CLP pictogram check** | Works out which GHS pictograms the H-phrases require (incl. the CLP precedence rules), shows missing or unexpected ones, and suggests them when a PDF only has images. |
| **Data sheet status** | Up to date · due for review · missing · not required, per product. Each company chooses its review age (1–10 years). Older versions are kept as history. |
| **Overview** | Counts and a "needs attention" list on the home page: missing data sheets first, then the oldest. |
| **Inventory** | Search as you type (name, supplier, location, H-code, pictogram), quick filters, location per product, duplicate warning. |
| **Export** | Excel and printable PDF (A4 landscape, with pictogram images). Choose location, filters, date ranges, sorting and columns. |
| **Stored originals** | The uploaded PDF is stored and opens from the product page. |
| **Accounts and companies** | Email and password sign-in. Each company sees **only its own data**. Colleagues join with a one-time invitation link. |
| **Company settings** | Company name, organisation number, review age. |

**Coming next (v0.8.0):** a risk assessment per product, where SDBkoll suggests exposure routes, risk level
and protective measures from the H-phrases (the rules are already built and tested). See the [roadmap](docs/roadmap.md).

> SDBkoll is a support tool. It does not replace the employer's legal responsibility or professional advice.

## How it is built

```mermaid
flowchart LR
    Web["<b>Web</b><br/>Blazor pages, sign-in,<br/>downloads"] --> Application
    Infrastructure["<b>Infrastructure</b><br/>PostgreSQL (EF Core), PDF reading,<br/>Excel and PDF writing, accounts"] --> Application
    Application["<b>Application</b><br/>use cases: add product, read data sheet,<br/>list, export, overview"] --> Domain
    Domain["<b>Domain</b><br/>products, H-phrases, pictograms, CLP rules,<br/>data sheets, companies, risk rules"]
```

| Area | Choice |
|------|--------|
| Language and platform | C# on **.NET 10** (LTS) |
| Web | **Blazor** Web App: server rendering, interactive where it helps |
| Architecture | **Clean Architecture**: the business rules (Domain) depend on nothing; the database and the UI can be replaced |
| Database | **PostgreSQL 17** with **EF Core 10** and versioned migrations |
| Accounts | **ASP.NET Core Identity**: hashed passwords, lockout after failed attempts, antiforgery protection |
| Documents | PdfPig (reading PDF), DocumentFormat.OpenXml (Excel), PDFsharp-MigraDoc (PDF) |
| Tests | **xUnit**, about **580 automated tests**: domain rules, use cases, a real PostgreSQL in Docker (Testcontainers), and the web pages run in memory like a browser |
| Quality | GitHub Actions on every change: format check, build with **warnings as errors** and .NET analyzers, all tests, and a check that the database model matches the migrations |

### Engineering choices worth a look

- **Data separated per company** ([decision 0009](docs/decisions/0009-accounts-with-aspnet-core-identity.md)):
  every query is filtered by the signed-in user's company in one place (EF Core query filters), and changing
  another company's data fails even with a valid id. Tests prove it.
- **Invitation links** store only a SHA-256 fingerprint of the code, work once, expire after 7 days, and are
  claimed in one database statement, so two people cannot use the same link.
- **Rules before AI** ([decision 0006](docs/decisions/0006-rule-based-extraction-first.md)): data sheet reading
  uses fixed, testable rules, so results are predictable and explainable. A sample library of data sheet texts
  with expected results runs in CI. Real manufacturer PDFs are tested privately and never published.
- **Every decision is written down** in [docs/decisions](docs/decisions): why .NET and Clean Architecture,
  the company-defined review age, storing PDFs in the database, the license, accounts, and the risk assessment
  rules.
- **Small steps:** the project has been built in about 70 small pull requests, each with tests and a
  [changelog](CHANGELOG.md) entry.

## Run it on your computer

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and
[Docker Desktop](https://www.docker.com/products/docker-desktop/).

**1. Get the code**

```bash
git clone https://github.com/aobeid1979/SDBkoll.git
cd SDBkoll
dotnet tool restore
```

**2. Start the database** (PostgreSQL in Docker, only reachable from your own computer)

```bash
cp .env.example .env        # Windows: copy .env.example .env
```

Choose a password in `.env` (the file is never committed), then:

```bash
docker compose up -d
```

**3. Create the tables** (use the password from `.env`)

```bash
dotnet ef database update --project src/SDBkoll.Infrastructure --connection "Host=localhost;Port=5432;Database=kemikoll;Username=kemikoll;Password=<your password>"
```

**4. Tell the app where the database is** (stored with .NET User Secrets, outside the project folder)

```bash
dotnet user-secrets set "ConnectionStrings:SDBkoll" "Host=localhost;Port=5432;Database=kemikoll;Username=kemikoll;Password=<your password>" --project src/SDBkoll.Web
```

**5. Start the app**

```bash
dotnet run --project src/SDBkoll.Web
```

Open the address shown in the terminal, click **Create one** and register your company. Add a product by
uploading a safety data sheet. To add a colleague, open **Users** and create an invitation link.

**Run the tests** (Docker must be running; the tests start their own temporary database):

```bash
dotnet test
```

<details>
<summary>More for developers: troubleshooting, migrations, Docker commands</summary>

**If the app stops at startup**, it says why in one line:

- *Cannot reach the PostgreSQL database* → start Docker Desktop and run `docker compose up -d`.
- *The database is missing these migrations* → run the command in step 3.

**After changing the database mapping**, add a migration and commit it (CI fails without it):

```bash
dotnet ef migrations add <DescriptiveName> --project src/SDBkoll.Infrastructure --output-dir Persistence/Migrations
```

**Docker commands**

| Task | Command |
|------|---------|
| Stop (data is kept) | `docker compose down` |
| Start again | `docker compose up -d` |
| Check status (should be *healthy*) | `docker compose ps` |
| Delete all data | `docker compose down -v` |

The local database and Docker names are still `kemikoll` (the project's earlier name), so existing data is kept.

`dotnet watch --project src/SDBkoll.Web` restarts the app when you save a file.

</details>

## Project structure

```
src/
  SDBkoll.Domain/          Business rules: products, H-phrases, pictograms and CLP rules,
                           data sheets, review policy, companies, risk assessment rules.
  SDBkoll.Application/     Use cases and the interfaces they need (storage, PDF reading, export).
  SDBkoll.Infrastructure/  PostgreSQL with EF Core and migrations, PDF reading, Excel/PDF writing, accounts.
  SDBkoll.Web/             Blazor pages and the composition root (Program.cs).
tests/
  SDBkoll.Domain.Tests/          Business rules.
  SDBkoll.Application.Tests/     Use cases, PDF parsing, data sheet sample library.
  SDBkoll.Infrastructure.Tests/  Storage against a temporary PostgreSQL (Docker).
  SDBkoll.Web.Tests/             The whole app in memory; pages used like a browser (Docker).
docs/
  roadmap.md                     Versions: done and planned.
  decisions/                     Architecture decision records.
```

## Roadmap

| Version | Content | Status |
|---------|---------|--------|
| 0.2–0.4 | Domain model, first screens, PostgreSQL | ✅ |
| 0.5 | Fill in from a PDF data sheet, edit, search, Excel/PDF export | ✅ |
| 0.6 | Stored PDFs, locations, export per room | ✅ |
| 0.7 | Accounts, companies with separate data, invitations, settings | ✅ |
| 0.8 | Overview ✅, web page tests ✅, risk assessment per product (in progress), reminders | ⏳ |
| 1.0 | Hosting and a free pilot with three workshops | planned |

Details in [docs/roadmap.md](docs/roadmap.md); every change is in the [CHANGELOG](CHANGELOG.md).

## About the author

SDBkoll is built by **Ammar Obeid** ([@aobeid1979](https://github.com/aobeid1979)), a .NET web developer
(YH, Jönköping) with a background as a **chemist** and as a **CNC operator**. The idea comes from both
sides of that background: knowing what a safety data sheet says, and seeing how hard it is for a small
workshop to keep them in order.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for the branch, commit and pull request rules.

## License

Copyright (C) 2026 aobeid1979

SDBkoll is free software under the **GNU Affero General Public License version 3** ([LICENSE](LICENSE)).
You may use, study, change and share the code. If you run a modified version as a service for others,
you must make its source code available to its users under the same license
([decision 0005](docs/decisions/0005-license-agpl.md)).

The GHS pictogram images are third-party files; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
