# LedgerLens · AI invoice and receipt reader

LedgerLens reads invoices and receipts (PDF or photo) with Claude, shows what it found next to the document, and points the reviewer at anything that doesn't add up. Approved documents go into a list that exports to Excel or CSV.

It is built for the boring part of bookkeeping: a small business or an accounting office gets a pile of bills every month, and someone types vendor, date and totals into a spreadsheet. LedgerLens does the typing; a person still makes every decision.

> **Live demo:** https://invoice-extractor-black.vercel.app (demo mode: the four sample documents work without an API key)
>
> ![LedgerLens review screen](docs/screenshot.png)
> _Add a screenshot to `docs/screenshot.png` after your first run._

## What it does

1. **Upload** a PDF, PNG, JPEG or WebP file (or pick one of four sample documents).
2. **Claude reads it** and returns vendor, tax ID, document number, dates, currency, line items, subtotal, tax and total, with a confidence score per field.
3. **The server checks the numbers:** do the lines add up to the subtotal? Does subtotal plus tax equal the total? Does the tax match the printed rate? Is the date in the future, or the due date before the issue date? Fields the AI wasn't sure about are flagged too.
4. **The reviewer fixes what's wrong** in a form next to the document preview. Every edit is checked again on the server, and approval stays locked until the required fields are filled in.
5. **Export** the approved documents to Excel (a Documents sheet and a Line items sheet) or CSV.

## Features

- **Vision and structured outputs.** PDFs go to Claude as document blocks and photos as image blocks. The answer is constrained to a strict JSON schema, so it always parses.
- **Human review screen** with field-level highlighting, AI notes ("the printed total is 2.00 higher than subtotal plus tax"), editable line items and a one-click "quantity × unit price" fix.
- **Duplicate warning** when a bill with the same vendor and number (or vendor, date and total) is already in the list.
- **Multi-language documents.** Dates and number formats are read in the document's own convention: `15.12.2026` and `1.234,50 TL` on a Turkish invoice, `12/21/26` on a US receipt.
- **Mixed currencies** are never added together; the list shows a total per currency.
- **Privacy by design.** Files are processed in memory and never written to disk. The approved list lives in the browser (localStorage) until you export or clear it.
- **Demo mode** that runs without an API key, using prepared results for the sample documents.
- **Daily usage limit** per visitor and for the whole site, so a public demo can't run up the AI bill. Failed reads don't count.
- **Prompt-injection guard.** The document is treated as data; text inside it can't change the instructions.
- **File type checks by content,** not by file name, and a size limit.
- **CSV injection protection:** cells that a spreadsheet would run as a formula are defused.
- **91 automated tests:** 70 for the API (xUnit, including a fake Claude API and full HTTP tests with `WebApplicationFactory`) and 21 for the Angular app (Vitest).

## Tech stack

| Layer | Choice |
|---|---|
| API | ASP.NET Core 10 minimal API, C# |
| AI | Claude API via the official `Anthropic` NuGet package (vision, structured outputs) |
| Excel export | ClosedXML |
| Front end | Angular 22 (standalone components, signals, new control flow), plain CSS |
| Tests | xUnit + `Microsoft.AspNetCore.Mvc.Testing`; Vitest with Angular's unit-test builder |
| Hosting | One Docker image: the API serves the Angular build |
| CI | GitHub Actions: build and test both projects on every push |

## How it works

```
Angular app ──POST /api/extract (file)──▶ ASP.NET Core API
                                            │ 1. check size and file type (magic bytes)
                                            │ 2. take one from the daily quota
                                            │ 3. send the file to Claude ─────▶ Claude API
                                            │    (strict JSON schema)  ◀────── JSON answer
                                            │ 4. normalize: trim, round, validate dates
                                            │ 5. run the review checks
            ◀── document + issues + status ─┘
Reviewer edits ──POST /api/check──▶ same checks, no AI call
Approve → list in localStorage ──POST /api/export──▶ .xlsx / .csv
```

Design choices worth knowing:

- **The AI reads, the server checks.** Claude is told never to calculate or guess a value. The arithmetic checks live in plain C# (`DocumentChecker`), so they are fast, free, deterministic and unit tested.
- **The system prompt and schema never change between requests,** so the document can't alter them and they can be cached.
- **Confidence below 75% becomes a warning,** so a blurry total is checked by a person instead of slipping through.
- **Schema enforcement failures are retried once,** and refusals, cut-off answers and API errors become messages a user can act on.
- **Refusal fallback.** On models that support it, the request opts into the API's server-side fallback, so a rare false-positive refusal is retried on another model.
- **No database.** The tool is stateless on purpose: nothing about a user's invoices stays on the server.

### Review checks

| Check | Example message |
|---|---|
| Required fields | The vendor name is missing. |
| Line arithmetic | Line 2: 2 × 75.00 is 150.00, not 75.00. |
| Lines vs subtotal | The lines add up to 47.40, but the subtotal is 45.40. (Lines that include tax may match the total instead.) |
| Subtotal + tax vs total | Subtotal plus tax is 38.16, but the total is 40.16. |
| Tax vs printed rate | 20% of 100.00 is 20.00, but the tax is 18.00. |
| Dates | The document date is in the future. / The due date is before the document date. |
| Currency | "EURO" is not a three-letter currency code. |
| Low confidence | The AI was not sure about this value (62% confident). |

## Run it locally

Requirements: .NET 10 SDK and Node.js 22 or later.

```bash
git clone https://github.com/<your-username>/invoice-extractor.git
cd invoice-extractor

# Terminal 1: the API on http://localhost:5080
cd api
dotnet run --project LedgerLens.Api

# Terminal 2: the Angular app on http://localhost:4200 (forwards /api to port 5080)
cd web
npm install
npm start
```

Without a key the app starts in **demo mode**: the four sample documents work, other uploads get a friendly message.

To read your own documents, give the API a Claude credential and restart it:

```bash
cd api
dotnet user-secrets set ANTHROPIC_API_KEY "sk-ant-..." --project LedgerLens.Api
```

Create a key at [platform.claude.com](https://platform.claude.com) under Settings > API keys. You can also sign in with the `ant` CLI instead of using a key: `ant auth login   # or set ANTHROPIC_API_KEY, ant CLI: https://platform.claude.com/docs/en/cli-sdks-libraries/cli/quickstart`. With the CLI sign-in there is no key for the app to see, so also set `Extraction__Mode=Live`.

### Tests

```bash
cd api && dotnet test          # 70 tests
cd web && npm test             # 21 tests
```

### Settings

Set these as environment variables (use `__` for nesting), in `appsettings.json` or with `dotnet user-secrets`.

| Name | Default | Purpose |
|---|---|---|
| `ANTHROPIC_API_KEY` | none | Claude API key, server only. Without it the app runs in demo mode. |
| `Extraction__Mode` | `Auto` | `Auto` (live when a key is set), `Demo` or `Live` |
| `Extraction__Model` | `claude-opus-5-6` | Model to use. `claude-sonnet-5-6` or `claude-haiku-5-5` cost less per document. |
| `Extraction__MaxFileSizeMb` | `5` | Largest file accepted |
| `Extraction__DailyLimitPerVisitor` | `10` | Live reads per visitor per day (UTC) |
| `Extraction__DailyLimitGlobal` | `100` | Live reads for the whole site per day |
| `Proxy__TrustForwardedHeaders` | `false` (`true` in Docker) | Read the visitor's IP from `X-Forwarded-For`. Only enable behind a proxy. |
| `Cors__AllowedOrigins__0` | none | Only needed if the front end is hosted on another domain |

Claude Opus 5.6 requires an account with the standard 30-day data retention. If your account uses zero data retention, set `Extraction__Model=claude-opus-5-5`.

## Deploy

The `Dockerfile` builds the Angular app and the API into one image that serves both.

```bash
docker build -t ledgerlens .
docker run -p 8080:8080 ledgerlens                                 # demo mode
docker run -p 8080:8080 -e ANTHROPIC_API_KEY=sk-ant-... ledgerlens # live mode
```

On **Render** (or Railway, Fly.io): create a new Web Service from the GitHub repository, choose the Docker runtime, and add `ANTHROPIC_API_KEY` (plus any of the limits above) as environment variables. The container reads the port from `$PORT`. Health check path: `/healthz`.

For a public demo, also set a monthly spend limit on the API key in the Claude Console as a second safety net. The daily limits are kept in memory, so each instance counts on its own and the counts reset on restart. That's fine for a portfolio demo; a real product would keep them in a shared store such as Redis.

## Project structure

```
api/
  LedgerLens.Api/
    Program.cs                  # setup: mode, DI, limits, static files
    Endpoints/ApiEndpoints.cs   # /api/status, samples, extract, check, export
    Extraction/                 # Claude extractor, demo extractor, prompt + schema, normalizer, file sniffing
    Review/DocumentChecker.cs   # the arithmetic and sanity checks
    Export/                     # Excel (ClosedXML) and CSV
    Infrastructure/             # daily quota, JSON settings
    Samples/                    # fictional sample documents and their expected results
  LedgerLens.Tests/             # unit and HTTP integration tests
web/
  src/app/
    app.ts / app.html           # page shell and flow
    upload-panel.ts             # drop zone and samples
    review-panel.ts             # preview + editable form + live re-checks
    batch-table.ts              # approved list and export
    batch.store.ts              # signal store kept in localStorage
    api.service.ts, review.ts, models.ts
tools/samples/make_samples.py   # regenerates the sample PDFs and photos
Dockerfile, .github/workflows/ci.yml
```

## Sample documents

All four samples are fictional and generated by `tools/samples/make_samples.py`: an English design studio invoice in USD, a Turkish software invoice in TRY with 20% VAT, a café receipt in EUR with VAT-inclusive prices, and a tilted, blurry hardware store receipt whose printed total is 2.00 too high, to show the review flow. No real business, person or tax number is used.

## Ideas for next steps

- Read several pages or a whole folder in one go, using the Message Batches API at half the cost.
- Map vendors to expense categories and learn from the reviewer's corrections.
- Push approved documents straight into accounting software (QuickBooks, Xero, Paraşüt) instead of exporting a file.
- Highlight on the preview where each value was found.

## License

MIT
