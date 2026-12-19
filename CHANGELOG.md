# Changelog

All notable changes to SDBkoll (called KemiKoll until version 0.5.0) are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Risk assessment, step 1 of 4 ([decision 0010](docs/decisions/0010-risk-assessment-per-product.md), now *Accepted*): the domain model `RiskAssessment` (use, amount, frequency, exposure routes, risk level, protective measures, situations, accidents, further actions, result, next assessment, assessed by/at) and `RiskRules`, which suggest the severity, exposure routes, risk level, protective measures and special rules (CMR, allergenic, flammable) from the H-codes. No page yet.
- **Overview** on the home page: the number of products, missing data sheets, data sheets due for review (with the company's review age) and up-to-date ones, a note about pictogram problems, and a "Needs attention" list (missing first, then the oldest data sheets, at most 10) with a link to each product. A new company sees a welcome with "Add your first product". The menu item "Home" is now "Overview".
- The product list can open with a quick filter from the address, for example `/products?filter=NeedsAttention` (used by the overview).
- Tests of the web pages (`tests/SDBkoll.Web.Tests`): the real app runs in memory with a temporary PostgreSQL, and the tests use the pages like a browser: sign-in required, register, company settings (open, save, mistakes) and joining with an invitation link.

### Fixed
- The test `Parse_WindowsLineBreaks_GiveSameResult` failed in a Windows checkout (the test text already had Windows line breaks).

## [0.7.0] - 2026-12-19

SDBkoll now has accounts. Each workshop signs in, has its own company and sees only its own
inventory. Colleagues join with an invitation link, and each company chooses its own review age.

### ⚠️ Upgrading from 0.6.0
- Run `dotnet tool restore`, then `dotnet ef database update --project src/SDBkoll.Infrastructure --connection "…"`.
  Four migrations are applied: `AddUserAccounts`, `AddCompanies`, `AddProductCompany` and `AddInvitations`.
- A database connection is now required. Then open the app and click **Create one** to register.
- Products from before are moved into a company called "My company" (or the first registered company).

### Added
- **Sign-in** with email and password (ASP.NET Core Identity, [decision 0009](docs/decisions/0009-accounts-with-aspnet-core-identity.md)): every page and download needs a signed-in user; sign out from the top bar. Passwords need at least 10 characters with upper case, lower case and a digit; 5 wrong attempts lock the account for 5 minutes.
- **Companies:** registering creates the company (name, optional organisation number) and its first user. The company name is shown in the top bar.
- **Each company sees only its own data:** lists, search, editing, data sheets, PDF files and exports show only the signed-in user's company. Changing or deleting another company's product or data sheet fails, even with its id.
- **Invite a colleague:** the new **Users** page lists the company's users and creates invitation links. A link works once and for 7 days, can be cancelled, and only a SHA-256 fingerprint of it is stored. The colleague opens the link (`/account/join`), chooses an email and a password, and joins the company.
- **Company settings** page: company name, organisation number, and the review age for safety data sheets (1–10 years, default 3). The product list, its filters and the Excel/PDF export use the company's review age for "due for review".
- CI: when a migration is missing, EF Core generates it and CI prints it in the log for review.

### Changed
- **The database is required:** without a connection string the app stops at startup with the command to configure it, instead of keeping data in memory.
- The example products added at startup in Development are gone: each company starts with an empty inventory.
- Identity, EF Core and `dotnet-ef` updated to **10.0.16**, which fixes GHSA-47j5-f64q-w7xc in ASP.NET Core Identity.

## [0.6.0] - 2026-12-09

The app is now called SDBkoll. The original data sheet PDF is stored and can be opened,
products have a location, and the inventory can be exported per location.

### Changed
- **Renamed from KemiKoll to SDBkoll** (SDB = *säkerhetsdatablad*, safety data sheet), to match the domain name. Projects, namespaces, the solution, page titles, PDF footer and export file names (`sdbkoll-inventory-….xlsx/.pdf`) use the new name. The local database and Docker names stay `kemikoll`, so existing data is kept. A connection string saved under the old key `ConnectionStrings:KemiKoll` still works, with a warning at startup.

### Added
- Data sheet sample library: sample texts with expected results (`tests/…/Documents/Samples`, run in CI), and a private folder `samples/private/` for your own real PDFs, checked locally by `dotnet test` and never uploaded (see `samples/README.md`).
- Export by location: choose a location on the export page (for example one kemikalieförteckning per room), and tick the new **Location** column for Excel and PDF. The chosen location is written under the title.
- Location suggestions: the Location field suggests the locations already used (one spelling each), so the same place is typed the same way. The search box on the product list (and the export page) also finds products by location.
- Location per product (optional, for example "Paint room"): on the add and edit pages and as a column in the product list (migration `AddProductLocation`; existing products have none). The duplicate warning now compares name, supplier **and** location, so the same product in two places can be added without a warning.
- Open the stored data sheet PDF from the edit page: the file name is a link (📄) that opens the PDF in a new tab (`GET /datasheets/{id}/file`, shown inline, original file name for "Save as"). The PDF uploaded on "Add product" or as a new version is now stored. Data sheets added earlier show "(file not stored)".
- Data sheet PDF files are stored, so the original can be opened later: `IDataSheetFileStore` (database: table `safety_data_sheet_files`, migration `AddDataSheetFiles`; or in memory), file checks (`DataSheetFileRules`: a PDF, at most 20 MB). Adding a product or a data sheet stores the file when one is given; removing a data sheet or deleting a product removes its file. ([decision 0008](docs/decisions/0008-store-data-sheet-files-in-database.md))

## [0.5.0] - 2026-11-29

Upload a safety data sheet and the product is filled in. Edit, search, filter and
export the inventory to Excel and PDF.

### Added
- Read the text of PDF files (`IPdfTextReader`, PdfPig 0.1.16) with limits for untrusted uploads: 20 MB, 100 pages. (#22)
- Find hazard codes, pictogram codes, revision date, language, product name and supplier in a safety data sheet with fixed rules (`SafetyDataSheetTextParser`, `ReadSafetyDataSheet`). (#23)
- Upload a safety data sheet PDF on the "Add product" page: the form is filled in with the suggestions; the data sheet (revision date, language, file name) is saved together with the product.

- CLP pictogram rules (`PictogramRules`): required pictograms from the H-codes with the Article 26 precedence rules. Used to suggest pictograms when a data sheet shows them only as images, to check the form live (with "Use the pictograms that match the H-codes"), and to show "Missing / Not expected" in the product list. ([decision 0007](docs/decisions/0007-pictograms-from-hazard-statements.md))

- **Edit and delete products**: "Edit" link in the product list, edit page with the same form and CLP check, delete with confirmation (data sheets are deleted too).
- **Data sheets on the edit page**: list (newest first, older kept as history), correct revision date and language, remove with confirmation, add a newer version by uploading its PDF — with an offer to take over its H-codes and pictograms when they differ.

- Export page helps choose dates: it shows the dates the products really have under each range, counts the products that will be exported while you choose, and warns (with "Clear dates") instead of downloading an empty file. Also warns when a range has From after To.
- PDF export shows the pictograms as images (the red GHS diamonds), not as codes.
- PDF export: "Download PDF" on the export page gives a printable A4 landscape kemikalieförteckning with the same products, columns and filter line as Excel; header row repeated on every page, page numbers in the footer (`MigraDocInventoryPdfWriter`, PDFsharp-MigraDoc 6.2.4, MIT; font Noto Sans, OFL, built in).
- Export page: choose the columns (product name always included); new optional columns "Added" and "Last edited".
- Export page (`/products/export`, the "Export…" button on the list): choose filter, search, data sheet revision / added / last edited date ranges and sort order before downloading the Excel file. The chosen options are written under the title in the file.
- Products remember when they were added and last edited (`AddedAt`, `LastChangedAt`; migration `AddProductDates`, existing products get the migration time). Shown on the edit page. Saving without changes keeps the old date.
- "Export to Excel" exports what the list shows: the current search and quick filter are used, and written under the title in the file.
- "Export to Excel" on the product list: downloads the whole inventory (kemikalieförteckning) as an .xlsx file with title, export date, filter buttons and a frozen header row (`ExportInventory`, `OpenXmlInventorySpreadsheetWriter`, DocumentFormat.OpenXml 3.5.1, MIT).
- Quick filters above the product list (All, Needs attention, Hazardous) with counts; they replace the summary line and work together with the search box.
- Search box above the product list: filters by name, supplier, hazard code or pictogram code while typing; several words must all match.
- Duplicate warning when adding a product with the same name and supplier as an existing one, with a link to it and a "Save anyway" button.
- Startup check of the database: if it cannot be reached or is missing migrations, the app stops with one clear message and the fix (instead of a long error on the first page).

### Changed
- `AddProduct` can save a data sheet together with the product; the data sheet is validated before anything is saved.
- The product fields and the pictogram check are a shared component (`ProductFormFields`), used by the Add and Edit pages.
- Data sheet extraction tested with real files and improved: dates with month names ("25 January 2021", "25 januari 2021"), more revision-date labels ("Effective date", "Date of latest revision", "Senast reviderad" …), "Product identifier" as fallback for the name, supplier chosen by company-name ending (AB, Ltd., GmbH …), table layouts with label and value on one line.
- New warnings: document is not a safety data sheet (e.g. a technical data sheet); no H-codes in section 2.

### Fixed
- Words like "supplier's" in running text were taken as the supplier label.
- Supplier is now found under the section 1.3 heading when there is no "Supplier:" label (common in Swedish data sheets).
- A second field on the same line ("Solvent Version: 8") is no longer added to the product name.

## [0.4.0] - 2026-11-21

Data is stored in PostgreSQL and survives a restart.

### Added
- README, contributing guide, roadmap, changelog and architecture decision records.
- GNU AGPL v3 license.
- Local PostgreSQL 17 database in Docker (`docker-compose.yml`, `.env.example`).
- EF Core with PostgreSQL: `KemiKollDbContext` and table mappings for products and safety data sheets.
- `KemiKoll.Infrastructure.Tests` with tests for the database mapping.
- EF Core migrations: `InitialCreate`, `dotnet ef` tool pinned in `.config/dotnet-tools.json`, CI check for missing migrations. (#20)
- **The app stores products and data sheets in PostgreSQL** when the connection string `KemiKoll` is set (User Secrets in Development); otherwise in memory.
- Integration tests against a real PostgreSQL container (Testcontainers).

### Changed
- Example data is only added when the inventory is empty.

## [0.3.0] - 2026-11-19

First version with a user interface.

### Added
- Product list page (`/products`) with name, supplier, hazard statements and hazardous yes/no. (#13)
- Navigation bar and base styles. (#13)
- "Add product" form (`/products/new`) with validation messages. (#14)
- Safety data sheet status per product: up to date, due for review, missing, not required. (#15)
- `AddSafetyDataSheet` use case and in-memory data sheet storage. (#15)
- Official GHS pictogram images in the product list and the form. (#16)
- `THIRD-PARTY-NOTICES.md` for the pictogram files. (#16)
- `AddProduct` and `ListProducts` use cases with in-memory product storage. (#12)
- Example products in Development mode, covering every data sheet status. (#13, #15)

## [0.2.0] - 2026-11-16

The domain model: all business rules, no database or UI.

### Added
- `HazardStatement`: H-phrase codes with CLP category. (#7)
- `ChemicalProduct`: name, supplier, hazard statements, pictograms. (#8)
- `SafetyDataSheet` and `ReviewPolicy` (company-defined review age, default 3 years). (#9)
- `Pictogram` with official CLP Annex V names, and `PictogramCodes` for GHS01–GHS09. (#10)
- `OrganizationNumber` (Swedish, Luhn check), `Company` and `Workplace`. (#11)

### Project setup
- Clean Architecture solution on .NET 10, xUnit tests with architecture rules,
  shared build rules, GitHub Actions CI and branch protection. (#1–#6)

[Unreleased]: https://github.com/aobeid1979/SDBkoll/compare/v0.7.0...HEAD
[0.7.0]: https://github.com/aobeid1979/SDBkoll/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/aobeid1979/SDBkoll/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/aobeid1979/SDBkoll/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/aobeid1979/SDBkoll/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/aobeid1979/SDBkoll/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/aobeid1979/SDBkoll/releases/tag/v0.2.0
