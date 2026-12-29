# RISKS

### R-001 [MEDIUM] Word path unverified locally — RESOLVED 2026-12-03 (T-012)
- LibreOffice was missing on the dev PC. `pwsh eng/kamala.ps1 setup` now installs it; `kamala.ps1 test -RequireEngines`
  ran the Word tests locally (72 passed, 0 skipped), and the `kamala.yml` workflow enforces them in CI.

### R-002 [MEDIUM→LOW] Engines run with the API's OS identity — OPEN (narrowed by T-015)
- Done (T-015, D-017): each engine run is confined by the OS. Windows Job Object: per-process memory cap, 16 processes
  max, no breakaway, no desktop/clipboard/atoms, crash dialogs off, everything killed when the run ends. Linux
  rlimits: memory, 2 GiB file size, no core dumps. Plus memory-safe Rust decoding, size/pixel/page limits, timeouts and
  a stripped environment.
- Still open: an engine exploit can read and write what the API's user can. Follow-up, once Kamala has a deployment
  (there is none yet): run engines as a separate low-privilege identity (AppContainer or a dedicated account on
  Windows; a non-root container or bubblewrap namespace on Linux) with access only to the job folder.

### R-003 [LOW] In-memory job index — OPEN (accepted)
- Results are lost on restart and not shared across instances. Single instance only (documented behaviour).

### R-004 [LOW] PDF to Word is layout-approximate — OPEN (accepted)
- Paragraphs, fonts and pictures carry over; tables and multi-column layouts are not rebuilt; scanned pages become
  pictures (no OCR).

### R-005 [LOW] WebP output is lossless only — OPEN (accepted)
- Pure-Rust encoder; for small lossy files use JPEG.

### R-006 [LOW] Upscale model provenance — OPEN (accepted)
- Third-party ONNX export; integrity enforced by SHA-256, provenance not cryptographically signed.

### R-007 [LOW] Anonymous API — OPEN (accepted)
- Protected by per-IP rate limit and size limits only; add auth if exposed publicly at scale.

### R-008 [LOW] Word tool pages don't check /v1/capabilities — RESOLVED 2026-12-03 (T-011)
- Without LibreOffice on the server, Word tools only fail after upload. Fix: tool.js reads capabilities and disables Run with a notice.

### R-009 [HIGH] Known vulnerabilities in ASP.NET Core Identity 10.0.13 — RESOLVED in code 2026-12-28 (T-024); servers still need .NET 10.0.16
- CVE-2026-133289 (GHSA-fq9x-gv3c-8fxr, high 7.5): crafted text makes sign-in use excessive CPU, no account needed.
  CVE-2026-136581 (GHSA-47j5-f64q-w7xc, moderate 6.5): denial of service in passkeys by a signed-in user.
- Both published 2026-12-10 and fixed in 10.0.16. The shared runtime is affected too, so every server also needs .NET 10.0.16.
  `eng/iis/setup-iis.ps1` only installs the Hosting Bundle when it is missing, so update the bundle by hand on an existing server.

### R-010 [MEDIUM] AppHub verdicts age — OPEN (accepted)
- Each verdict covers one commit, read on 2026-12-23, by reading only. A newer version can be better or worse. Each page shows the commit and date.

### R-011 [LOW] MarketDesk engine tests are not in CI — OPEN
- `node --test tests/MarketDesk/engine.test.mjs` runs locally. Adding it to `ci.yml` is an "ask first" change.

### R-012 [MEDIUM, was HIGH] Composa must be fixed before it is shipped as the Windows version — PARTLY FIXED (T-022)
- 2026-12-28: items 1-6 below are fixed in the owner's fork (pull request 1, merged), each with a test that failed first. System.Text.Json is not
  pulled in at all; the vulnerability scan of its 4 projects is clean. Still open: updates are not signed (they now come from the fork's own releases),
  the LOW `release.yml` item (workflow edits are "ask first"), the Lolly permission in writing, and the first release.
- 2026-12-29: the fixes were read again and hold. The new name, icon and app ID are in pull request 2 (open). Its CI has never run, so the Linux build and
  the Linux ImageMagick path are untested. Do not rename the GitHub repository after a release: installed copies only accept updates from
  `rajendrabraut/Composa` (`UpdateCheck.cs`, `AppInfo.Repository`).
- Read at dvdstelt/Composa 86529d3 (MIT, .NET 10 + Avalonia); nothing was run. Fix in the owner's fork, in this order:
  1. HIGH `Composa.Core/IO/ProjectFile.cs:161-166`: mask and image share a cache key, so a crafted project can corrupt memory.
  2. HIGH `IO/ImageFiles.cs:22-27`, `BundledImageMagick.cs:51`: the ImageMagick fallback skips the pixel limit and any format limit.
  3. MEDIUM `IO/Psd/PsdDescriptor.cs:48-75`: unlimited nesting. MEDIUM `ProjectFile.cs:229-233`, `Xcf/XcfReader.cs:50-66`: decompression bombs.
  4. MEDIUM `FileReveal.cs:20`, `IO/ImageMagick.cs:117,152`: helper programs started by name only.
  5. MEDIUM `UpdateCheck.cs`, `UpdateDownload.cs`: unsigned updates that would offer the original project's installer.
  6. MEDIUM `Mcp/ComposaTools*.cs`: AI control accepts any path, including network shares. LOW: `release.yml` permissions and unpinned actions.
- Also: System.Text.Json 10.0.10 needs 10.0.16; the "by permission" Lolly files (MPL-2.0) need written permission or MPL terms;
  a fork needs its own name, icons, app id and update feed.

### R-013 [LOW] Local database tests run on SQLite, not SQL Server — OPEN (accepted)
- Docker makes the owner's PC hang. Page tests run locally on SQLite in a scratch host; SQL Server locks, migrations and
  date functions are only proven by CI on a pull request.

### R-014 [HIGH] A signed-in member can affect other users through formatted text — RESOLVED 2026-12-29 (T-025)
- Found 2026-12-29 and confirmed by a small local check. It needs an account; visitors without one cannot use it. Fixed in
  `Commonlyz.Core/Markdown.cs`: text can no longer set HTML attributes, and links and images keep only web, mail and same-site addresses.
  A server is safe only once it runs a version with this fix.

### R-015 [MEDIUM] Open pages keep the old rights — OPEN (T-026)
- No component re-checks a user while a page stays open (`Program.cs` registers only the default provider). A deleted user, or an admin made a member,
  keeps those rights on a page that is already open. New page loads are re-checked by the sign-in cookie, by default every 30 minutes.

### R-016 [MEDIUM] Commonlyz sends no Content-Security-Policy of its own — OPEN (T-027)
- `CLAUDE.md` §4 says web pages run under a strict policy. That is true for Kamala and for MarketDesk's chart page, not for the rest of Commonlyz.

### R-017 [MEDIUM] Compose starts with known passwords — OPEN (T-028)
- `docker-compose.yml:9,11,29,33`: if the variables are not set, the database and first admin get passwords printed in this repository, port 1433 is open to
  the network, and the app connects as `sa`. Set `MSSQL_SA_PASSWORD` and `ADMIN_PASSWORD` before starting it anywhere but on your own PC.

### R-018 [MEDIUM] No rate limits on Commonlyz's public pages — OPEN (T-029)
- Anyone can send a published form without end. Anyone can book every free slot, and each booking sends an email to whatever address was typed. Sign-in
  locks one account after 5 failures but does not slow someone who tries many accounts.

### R-019 [MEDIUM] PDF to Word skips the pixel limit — OPEN (T-030)
- `engines/docengine/docengine/commands.py:211,255`. PDF to image has the limit (lines 108-109). Only the 4 GB memory cap per process stops a giant page.

### R-020 [LOW] An engine run can outlast its time limit — OPEN (T-031)
- `ProcessRunner.cs:83-85,105`: writing the input and reading the last output are outside the time limit. On Linux `EndRun` ends nothing, so a leftover child
  can keep a run, and its place in the queue, open. On systems other than Windows and Linux no limits apply at all. Kamala is not deployed yet.

### R-021 [LOW] An expired file can stay on disk — OPEN (T-033)
- `DiskJobStore.cs:97-103` forgets the job before deleting its folder, so a delete that fails is never tried again until restart. It can no longer be downloaded.

### R-022 [LOW] SlotBook cancel tokens are stored readable — OPEN (T-034)
- Someone who can read the database could cancel bookings. The other public links (ClientCollect) are stored hashed.

### R-023 [MEDIUM] The guard hook does not catch every push or merge — OPEN (T-035)
- Its own 75 tests pass. It misses `gh` with an option before the command (`gh -R owner/repo pr merge`), `gh pr --repo … merge`, commands after a single
  `&`, commands inside `bash -c` or `$( )`, `gh api graphql`, `gh release create`, and workflow files changed with `sed`.
- It lets a command through when it cannot answer. With under 400 MB free, 2 of 8 runs wrongly allowed a push that it blocks when run alone (cause not
  proven). One call took 10-14 s then, and the hook is stopped at 15 s.
- `main` has no protection on GitHub, so nothing behind the guard stops a direct push. GitHub's branch protection does not depend on this PC.
