# Roadmap

Each version ends with a git tag. Each item becomes one pull request.
The order puts something visible on screen early, then makes it real step by step.

## ✅ Phase 0 — Project setup
- [x] Folder structure, base configuration, solution and projects (#1–#3)
- [x] Test projects with architecture tests (#4)
- [x] CI on GitHub Actions and branch protection (#5)
- [x] Shared build and quality rules (#6)

## ✅ v0.2.0 — Domain model
- [x] Hazard statements (H-phrases) (#7)
- [x] Chemical products (#8)
- [x] Safety data sheets and review policy (#9)
- [x] GHS pictograms (#10)
- [x] Companies, organisation numbers and workplaces (#11)

## ✅ v0.3.0 — First screens
- [x] Product use cases with in-memory storage (#12)
- [x] Product list page (#13)
- [x] Add product form (#14)
- [x] Data sheet status in the list (#15)
- [x] Official GHS pictogram images (#16)

## ✅ v0.4.0 — Database
Data survives a restart. The screens do not change.
- [x] Local PostgreSQL database for development (Docker)
- [x] EF Core: database context and table mappings for products and data sheets
- [x] Database migrations (#20)
- [x] Use the database instead of in-memory storage

## ✅ v0.5.0 — PDF upload, editing and export
The main feature: upload a safety data sheet, and the product is filled in.
- [x] Upload a PDF on the "Add product" page
- [x] Extract text from the PDF (#22)
- [x] Find H-phrases, pictogram codes, revision date, product name and supplier with fixed rules ([decision 0006](decisions/0006-rule-based-extraction-first.md))
- [x] User checks and confirms the result in the existing form
- [x] Suggest and check pictograms from the H-codes ([decision 0007](decisions/0007-pictograms-from-hazard-statements.md))
- [x] Edit and delete products; correct, replace and remove data sheets (old versions kept as history)
- [x] Clear message at startup when the database is not usable (#30)
- [x] Duplicate warning when adding a product (#31)
- [x] Search and quick filters on the product list (#32, #33)
- [x] Products remember when they were added and last edited (#36)
- [x] Export page: filter, date ranges, sorting and columns, with hints and a live count (#35, #37, #38, #41)
- [x] Export the chemical inventory to Excel and PDF, with pictogram images (#34, #39, #40)

## ✅ v0.6.0 — Data sheet files and locations
- [x] Store the PDF file itself and open it from the edit page (#43, #44, [decision 0008](decisions/0008-store-data-sheet-files-in-database.md))
- [x] Location per product, with suggestions and search (#45, #46)
- [x] Export per location, and a Location column (#48)
- [x] Renamed to SDBkoll (#47)
- [x] Data sheet sample library, and private checks of real PDFs (#49). Real data sheets are not published, because they belong to their manufacturers.
- [ ] *Moved to later:* AI for the fields the rules cannot find

## ✅ v0.7.0 — Companies and accounts ([decision 0009](decisions/0009-accounts-with-aspnet-core-identity.md))
- [x] The database is required (#51)
- [x] User account tables (#52)
- [x] Sign in and register; every page requires sign-in (#53)
- [x] A company per registration (#54)
- [x] The signed-in user's company in the sign-in cookie (#55)
- [x] Each company sees only its own data (#56)
- [x] One company with several users: invitation links, Users page and join page (#57, #58)
- [x] Company settings, including its own review age (#59, #60, #61)
- [ ] *Moved to later:* automated tests of the web pages (sign-in, join, settings)

## ⏭️ v0.8.0 — Risk assessment and reminders
- [x] Automated tests of the web pages (#63)
- [x] Overview on the home page: missing and due data sheets, "Needs attention" list (#65)
- [ ] Risk assessment per product, suggested from the H-codes ([decision 0010](decisions/0010-risk-assessment-per-product.md)): domain, storage, page, visible in list, overview and export
- [ ] *Later:* reminders by email (needs an email service)

## v1.0.0 — Pilot
- [ ] Hosting
- [ ] Free pilot with three real workshops
- [ ] Feedback round and pricing
