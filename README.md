# Commonlyz

One self-hosted .NET 10 platform that replaces 18 everyday SaaS tools — one build, one database, one sign-in, one admin dashboard.

Frontend **and** backend are .NET, apart from MarketDesk's plain-JavaScript chart page: **Blazor Web App** (interactive server rendering, no JavaScript framework) on **ASP.NET Core 10**, **EF Core 10** and **SQL Server 2022**.

| Group | App | Instead of | Admin page | Public page |
|---|---|---|---|---|
| Personal tools | **ShortLink** — short links with click stats | Bitly | `/shortlink` | `/s/{slug}` |
| | **LinkHub** — link-in-bio pages | Linktree | `/linkhub` | `/p/{handle}` |
| | **PixelSqueeze** — compress/resize/convert images | TinyPNG | `/pixelsqueeze` | — |
| | **Journal** — private Markdown journal | Day One | `/journal` | — |
| | **SplitShare** — shared expenses | Splitwise | `/splitshare` | — |
| | **Budget** — envelope budgeting | YNAB | `/budget` | — |
| | **MarketDesk** — charts and paper trading on simulated prices | TradingView paper trading | `/marketdesk` | — |
| Workflows | **TimeTrack** — timers, weekly view, CSV | Toggl Track | `/timetrack` | — |
| | **FormFlow** — one-question-at-a-time forms | Typeform | `/formflow` | `/f/{slug}` |
| | **SlotBook** — booking pages | Calendly | `/slotbook` | `/book/{slug}` |
| | **StockRoom** — inventory ledger | Sortly | `/stockroom` | — |
| | **ClientCollect** — client request portal | Content Snare | `/clientcollect` | `/portal/{token}` |
| | **UploadCheck** — checks before a video goes live | a paper checklist | `/uploadcheck` | — |
| Team | **TaskBoard** — kanban with drag & drop | Trello | `/taskboard` | — |
| | **Wiki** — nested pages with history | Notion | `/wiki` | — |
| | **Chat** — channels, threads, real time | Slack | `/chat` | — |
| | **StatusBoard** — status page & incidents | Statuspage | `/statusboard` | `/status`, `/status.json` |
| | **AppHub** — outside apps with their safety verdicts | a folder of bookmarks | `/apps` | — |

## Run it

### Docker (everything)
```bash
cp .env.example .env          # set ADMIN_PASSWORD and MSSQL_SA_PASSWORD
docker compose up --build
```
Open http://localhost:8080 and sign in with `ADMIN_EMAIL` / `ADMIN_PASSWORD`. The first admin is created only when the database has no users.

### Local development
```bash
docker compose up -d sql                       # SQL Server 2022 on :1433
dotnet run --project src/Commonlyz.Web         # http://localhost:5100
```
To see real emails locally, run a catch-all SMTP server such as [Mailpit](https://mailpit.axllent.org) (`docker run -p 1025:1025 -p 8025:8025 axllent/mailpit`) and start the app with `Email__Host=localhost Email__Port=1025 Email__Security=None`.
Before the first run, give the first admin a password of your own. It stays in your user secrets, outside the repository:
```bash
dotnet user-secrets --project src/Commonlyz.Web set "Admin:Email" "admin@commonlyz.local"
dotnet user-secrets --project src/Commonlyz.Web set "Admin:Password" "<a password of your own>"
```
Every module's migrations run on startup.

### IIS (Windows, no Docker)
Needs an elevated PowerShell. The script enables IIS (with WebSockets, which Blazor Server needs), installs the
.NET Hosting Bundle if missing, and hosts the app at http://localhost:8090 on SQL Server LocalDB by default
(pass `-ConnectionString` for another server):
```powershell
dotnet publish src/Commonlyz.Web -c Release -o artifacts/iis
.\eng\iis\setup-iis.ps1 -Source artifacts\iis -AdminPassword '<choose one>'
.\eng\iis\smoke-test.ps1 -BaseUrl http://localhost:8090 -AdminPassword '<same>'
```
The `IIS` GitHub Actions workflow runs the same two scripts on a Windows runner for every push to `main` and every PR,
and uploads the published package as the `commonlyz-iis` artifact.

### Tests
```bash
dotnet test     # 153 tests; integration tests start SQL Server via Testcontainers (Docker required)
node --test tests/MarketDesk/engine.test.mjs     # MarketDesk's browser engine (Node 22+)
```

To reuse an already-running SQL Server instead of starting a container, set `COMMONLYZ_TEST_SQL` to a
connection string for it (no database name needed). The tests create a throwaway `commonlyz_test_<guid>`
database on it and drop it afterwards:
```bash
COMMONLYZ_TEST_SQL="Server=127.0.0.1,1433;User ID=sa;Password=...;TrustServerCertificate=True" dotnet test
```

## Architecture

```
src/
  Commonlyz.Core/        Module contract (IAppModule), DB helpers, shared Blazor components,
                         money/time-zone/CSV/Markdown helpers. No module depends on another.
  Commonlyz.Web/         The single host: Identity (users, roles), login, dashboard, user admin,
                         layout, module registration (ModuleCatalog.cs), migrations at startup.
  Modules/
    Commonlyz.Modules.<App>/   One Razor class library per app:
      <App>Module.cs           registration, endpoints, dashboard stats
      Data/                    DbContext in its own SQL schema + EF migrations
      <App>Service.cs          business rules (all writes go through here)
      Pages/                   admin pages ([Authorize])
      Public/                  anonymous pages (PublicLayout)
tests/Commonlyz.Tests/   Unit tests + Testcontainers integration tests for every module
eng/                     new-module.sh, register-module.py, add-migration.sh, dev-restart.sh
```

- **Separate projects, one build.** Each app is its own project and owns its own schema (`shortlink.*`, `timetrack.*`, …) with its own migrations history, inside one shared database. The host references every module and lists them in `ModuleCatalog.cs`.
- **Blazor Server everywhere**, except login and the static public pages (LinkHub profile, status page), which use static server rendering. Pages use `IDbContextFactory` with short-lived contexts, the right pattern for long-lived circuits.
- **Real-time chat** uses the Blazor circuit's existing connection through an in-process notifier. No extra hub, no JavaScript.

### Rules each app gets right (and tests)
| App | Rule |
|---|---|
| ShortLink | Slug uniqueness enforced by a unique index (10 concurrent creates → 1 wins); 302 redirects; redirect-loop and `javascript:` URLs rejected; clicks batched off the hot path |
| TimeTrack | One running timer per user (filtered unique index + `UPDLOCK`); weekly totals split at local midnight with NodaTime (DST-correct) |
| SlotBook | Overlap check + insert in one serializable transaction (10 concurrent bookings → 1 wins); only offered slots can be booked |
| StockRoom | Append-only ledger; stock can't go negative under concurrency; transfers are paired rows |
| SplitShare | Integer cents; shares always sum to the amount (largest-remainder rounding); balances sum to zero |
| Budget | Σ category available + Ready to assign = Σ account balances; transfers don't touch the budget |
| FormFlow | Publishing snapshots an immutable version; answers validated server-side; honeypot |
| ClientCollect | Magic-link tokens stored hashed; uploads served as attachments only; reminders stop when everything is accepted |
| UploadCheck | A video can only be published when every check is ticked; ticks and publishing lock the same row, so a check can't be undone mid-publish |
| MarketDesk | Simulated prices only: its page's Content-Security-Policy blocks every outside connection; every fill pays the spread |
| Wiki | Optimistic concurrency (stale saves rejected); no page can be moved under its own descendant; full revision history |
| Chat | Private channels enforced in one query used by channel list, messages, threads and search |
| LinkHub / StatusBoard | Unpublished profiles and draft links never public; resolving an incident restores components only if no other incident affects them |

## Configuration

| Setting | Purpose |
|---|---|
| `ConnectionStrings:Default` | SQL Server connection string |
| `Admin:Email`, `Admin:Password`, `Admin:DisplayName` | First admin, created on an empty database only |
| `Database:MigrateOnStartup` | Apply all module migrations at startup (default `true`) |
| `Email:Host`, `Email:Port`, `Email:Security` | SMTP server. Leave `Host` empty to write emails to the log instead. `Security`: `Auto` (default), `StartTls`, `SslOnConnect`, `None` |
| `Email:Username`, `Email:Password` | SMTP login (omit for servers that don't require auth) |
| `Email:FromAddress`, `Email:FromName` | Sender shown to recipients |
| `Email:DispatcherEnabled` | Run the delivery worker in this instance (default `true`; turn off on web-only nodes) |
| `AppHub:Urls:<slug>` | Address of your own copy of a reviewed app, shown as its Open button (the slug is the last part of its `/apps/…` page). Must be http(s). Apps marked "do not use" never get a button |
| `Email:MaxAttempts`, `Email:PollInterval`, `Email:BatchSize` | Retry and polling tuning (defaults 8, 10 s, 20) |

Environment variables use `__`, e.g. `ConnectionStrings__Default`, `Admin__Password`.

## Adding an app
```bash
./eng/new-module.sh Invoices                 # scaffold src/Modules/Commonlyz.Modules.Invoices
# write InvoicesModule : IAppModule, Data/InvoicesDb.cs, a service and pages
python3 eng/register-module.py Invoices      # project reference + ModuleCatalog + solution
./eng/add-migration.sh Invoices              # EF migration in the module's own schema
```

## Production notes
- Run behind a reverse proxy with HTTPS; set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.
- Data Protection keys are stored in the database, so sign-in cookies survive restarts and work across instances.
- Chat's real-time notifier and PixelSqueeze's temporary file cache are in-memory: run a single instance, or add a backplane (Redis / Azure SignalR) before scaling out.
- Email (SlotBook confirmations with cancel links, ClientCollect reminders) uses a **database outbox**: `INotificationSender` only queues, and a background dispatcher sends over SMTP (MailKit), with exponential backoff up to `MaxAttempts`. A slow or down mail server never fails a booking or page, and nothing is lost on restart. Rows are claimed with a lease (`UPDATE … OUTPUT` with `READPAST`), so several instances can run the dispatcher without double-sending. Admins can see delivery status, errors and retries, and send a test email, at **/email**.
- Back up the database (Azure SQL point-in-time restore, or `BACKUP DATABASE … TO URL`). ClientCollect uploads (10 MB each) live in it too.

## Kamala (convert, compress and edit, like iLovePDF)

A separate product in this repo: an ASP.NET Core 10 **API** plus an ASP.NET Core **MVC** website, with conversion
engines in the language that does each job best.

| Tool | Engine |
|---|---|
| PDF to JPG/PNG/WebP, images to PDF, PDF to Word, images to Word | Python `docengine`: PDFium (pypdfium2), pdfminer.six, python-docx |
| Word (DOCX, DOC, ODT, RTF) to PDF / images / DOCX | LibreOffice, headless, throwaway profile per job, macros off |
| Compress, resize, crop, aspect ratio, rotate, enhance, denoise, sharpen, reduce quality, format conversion | Rust `imgcore` (pure-Rust decoders: memory-safe on untrusted files) |
| AI upscale 2-4x | Real-ESRGAN general x4v3 (BSD-3) via ONNX Runtime on CPU, SHA-256 pinned |

All libraries are permissively licensed; AGPL tools (PyMuPDF, pdf2docx, Ghostscript) are deliberately not used.

```
src/Kamala.Domain          file kinds, image operations, conversion requests, validation (no dependencies)
src/Kamala.Application     use cases, ports (IImageEditor, IPdfRasterizer, IOfficeConverter...), conversion routes
src/Kamala.Infrastructure  engine adapters, process runner, magic-byte detection, disk job store
src/Kamala.Api             composition root + thin HTTP endpoints (/v1/...)
src/Kamala.Web             MVC site; the browser calls the API directly
engines/imgcore                     Rust image engine          engines/docengine   Python document engine
```
Adding a conversion is one new `IConversionRoute` class, registered in `AddFilesApplication`.

### Run locally
```powershell
pwsh eng/doctor.ps1          # what is installed and what is missing (changes nothing)
pwsh eng/kamala.ps1 setup    # Rust + imgcore, Python 3.13 + docengine venv, pinned model, LibreOffice, gh
pwsh eng/kamala.ps1 run      # API http://localhost:5280 + website http://localhost:5290, engines wired in
```
`setup` is safe to re-run and installs per user where it can (LibreOffice's installer asks for admin; skip it with
`-SkipLibreOffice`). Engines land in git-ignored folders: `engines/imgcore/target`, `.venv-docengine`, `models/`.
The model URL and SHA-256 are read from `.github/workflows/kamala.yml`, so CI and local use the same pin.
A missing engine only disables its tools (`GET /v1/capabilities` says which work, and the tool pages show it).
Without the script (IIS, Linux, containers), point the API at the engines with the settings
`Files:Engines:ImgcorePath`, `PythonPath`, `DocEngineDirectory`, `UpscaleModelPath` and `SofficePath`
(environment variables `Files__Engines__ImgcorePath`, …), as `eng/kamala.ps1` does.

### Security
Uploads are identified by their bytes, never by name or Content-Type; ZIP documents are checked for zip bombs; images
are limited to 50 megapixels before decoding. Engines run as separate processes with a stripped environment, a timeout
that kills the whole process tree, and a global concurrency cap. The OS also confines each engine run: on Windows a
Job Object caps memory per process (`Files:Engines:MaxProcessMemoryMb`, default 4096) and processes per run (16),
blocks desktop and clipboard access, and kills anything the engine leaves running; on Linux, kernel limits cap memory
(same setting) and file size (2 GiB) and disable core dumps. Engines still run as the API's own user, so give that
user access only to what the API needs. Files live in a private per-job folder, results are
reachable only through 128-bit random ids, and everything is deleted after 30 minutes. The API rate-limits per IP,
allows only the configured CORS origins, and sends `nosniff` and a `default-src 'none'` CSP; the website runs under a
strict CSP with no inline scripts. EXIF/GPS metadata is stripped from edited images.

### Tests
`dotnet test tests/Kamala.Tests` runs unit tests always and engine tests when `FILES_IMGCORE`, `FILES_PYTHON`,
`FILES_DOCENGINE`, `FILES_MODEL` and `FILES_SOFFICE` point at the engines. The `Kamala` workflow sets them all with
`FILES_REQUIRE_ENGINES=1`, so in CI a missing engine is a failure, not a skip. `cargo test` covers imgcore itself.
`pwsh eng/kamala.ps1 test -RequireEngines` runs both locally the way CI does.
