# PLAN

Spec hash: none (no `.agent/SPEC.md`; requirements below are the owner's chat requests of 2026-11-17).

## Requirements (owner, chat)
- REQ-1 Converter between Word, PDF and images in both directions, like ilovepdf.com.
- REQ-2 Image compression, resolution, aspect ratio and cropping online.
- REQ-3 Enhance image quality or deliberately decrease it.
- REQ-4 Main backend API in .NET 10; frontend ASP.NET MVC (or MAUI); Python/Rust engines where they are better.
- REQ-5 Clean Architecture + SOLID; secure, reliable and fast.

## Architecture overview (D-001..D-004)
```
Browser ──> Kamala.Web (MVC, static UI, strict CSP)
   └──────> Kamala.Api (/v1, rate limit, CORS allowlist)
              └─ Application (use cases, ports, conversion routes) ─ Domain (rules, validation)
              └─ Infrastructure ─┬─ imgcore (Rust process)
                                 ├─ docengine (Python process: PDFium, pdfminer, python-docx, ONNX Runtime)
                                 ├─ LibreOffice (headless process, locked-down profile)
                                 └─ DiskJobStore (per-job folders, 30 min retention)
```

## Tasks (milestone M1 Files)
| ID | Task | Status | Evidence |
|---|---|---|---|
| T-001 | Rust imgcore: ops + encoders + limits | done | cargo test; smoke_imgcore 12/12 |
| T-002 | Python docengine: pdf/images/docx/upscale | done | smoke_docengine 15/15 |
| T-003 | Domain + Application layers | done | unit tests |
| T-004 | Infrastructure adapters + job store | done | unit + integration tests |
| T-005 | API (endpoints, errors, limits, headers) | done | integration tests |
| T-006 | MVC frontend (17 tools, crop UI) | done (build) | browser check pending (T-008) |
| T-007 | Tests + Files CI workflow | done | PR #4 run 45018031155: 71 passed, 0 skipped |
| T-008 | End-to-end local run in browser | done | 13 non-Word tools produced correct output via the MVC UI; Word tools unavailable locally (R-001) |
| T-009 | Word conversions verified (LibreOffice) | done | CI Files run with /usr/bin/soffice; Word_to_pdf_and_images passed |
| T-011 | Tool pages check /v1/capabilities before upload (R-008) | done | ToolCatalogTests; browser check: missing engine, available engine, API unreachable |
| T-012 | Dependency scripts: eng/doctor.ps1, eng/kamala.ps1 setup / test / run — check: `pwsh eng/kamala.ps1 test -RequireEngines` | done | a62b40d; cargo 11 passed, Kamala.Tests 72 passed 0 skipped with every engine |
| T-013 | Project automation: CLAUDE.md, /pilot commands, reviewer agents, guard hook | done | guard.tests.ps1 39/39; template install test 16 files, no overwrite |
| T-014 | Fix review findings on T-011..T-013 (guard bypasses, project facts in skills, stacked-branch review base, docs drift) — check: guard.tests.ps1 75/75 | done | see PROGRESS 2026-12-03 T-014 |
| T-015 | Confine engine processes with OS limits (R-002) — check: `dotnet test tests/Kamala.Tests --filter ProcessSandbox` passes with FILES_PYTHON set | done | 3/3 (old runner: 2 fail); kamala.ps1 test -RequireEngines: cargo 11, Kamala.Tests 75 passed 0 skipped |
| T-016 | Doctor reports real state (SDK 10 behind an older dotnet, Docker engine running, gh logged in); kamala.ps1 puts per-user .NET first — check: `pwsh eng/doctor.ps1` with SDK 8 first on PATH reports .NET 10 ok | done | doctor: .NET ok (10.0.404), Docker and gh flagged with the right fix; kamala.ps1 logic resolves 10.0.404 |
| T-017 | Kamala workflow: retry and time-limit the LibreOffice install — check: extracted step script against a stalling fake apt-get (0, 2 and 3 stalls) | done | 0 stalls: 1 download, installed; 2 stalls: recovered on try 3; 3 stalls: exit 1, install never started |

## Traceability
| REQ | Tasks | Tests |
|---|---|---|
| REQ-1 | T-002, T-003, T-004 | ApiTests: Images_to_pdf_and_back_to_images, Pdf_to_word_keeps_text, Images_to_word_embeds_pictures, Word_to_pdf_and_images, Pdf_page_range_selects_pages; UseCaseTests routing |
| REQ-2 | T-001, T-005 | ApiTests: Compress_resize_and_crop_ratio, Interactive_crop_then_enhance_and_degrade, Target_file_size_is_met, Pad_to_ratio_and_rotate; cargo tests |
| REQ-3 | T-001, T-002 | ApiTests: Interactive_crop_then_enhance_and_degrade, Ai_upscale_doubles_resolution |
| REQ-4 | all | project structure |
| REQ-5 | T-003..T-005 | DomainTests, InfrastructureTests (zip bomb, content sniffing, id/expiry), ApiTests (headers, 404s, validation) |

## Tasks (milestone M2 Outside apps, owner request 2026-12-22)
Requirements (owner, chat): review every repo in the screenshots for security problems, bring the safe ones into Commonlyz with
a page each, fork repos that must be changed, and give Mac-only apps a Windows version.

| ID | Task | Status | Evidence |
|---|---|---|---|
| T-018 | Security review of the 14 repos in quarantine (nothing run) — check: a verdict with findings per repo | done | five reviewer reports; verdicts in `Catalog.cs` |
| T-019 | UploadCheck module (from YT-Channel-Saver) — check: UploadCheckTests | done | PR 7: all 4 checks passed; full flow in Edge 2026-12-28 |
| T-020 | MarketDesk module (from OpenTick, fixed) — check: engine tests, MarketDeskTests, browser | done | PR 7: all 4 checks passed; engine tests 10/10, again 2026-12-29 (not in CI, T-036) (5 of them failed before the review fixes); orders, limits and layout checked in Edge 2026-12-28 |
| T-021 | AppHub: one page per repo, launch link never shown for "do not use" — check: AppHubTests, PlatformTests | done | PR 7: all 4 checks passed; 15 pages open in Edge; no link for the 3 "do not use" apps |
| T-022 | Windows version of Compositor — check: reviewed, builds and starts on Windows from the owner's fork | in progress | fork https://github.com/rajendrabraut/Composa, pull request 1 (R-012 items 1-6) merged; pull request 2 (name Kamala Studio, icon, app ID) open. Left: T-037 to T-040 |
| T-023 | Forks of the repos that need changes: GenOffice, Concat, Anarlog, Vibe-Trading, Pascal Editor — check: per app, each High and Medium finding in `Catalog.cs` has a test that failed first | blocked(Q-008) | none of the five is forked; only Composa is |
| T-024 | Raise the Microsoft 10.0.13 packages to 10.0.16 (CVE-2026-133289, CVE-2026-136581) — check: build without NU1902/NU1903 | done | full build 0 warnings; 0 vulnerable packages in 27 projects |

## Tasks (milestone M3 Review follow-ups, audit of 2026-12-29)
In working order. "Owner first" means the owner must answer or act before the task starts. Findings: R-014 to R-023.

| ID | Task | Status | Evidence |
|---|---|---|---|
| T-025 | Make formatted text safe to show to other users (R-014, HIGH) — check: new cases in `CoreTests` fail first, then pass; normal formatting in TeamWiki and DailyJournal still works | done | `CoreTests`: 14 new cases failed on the old code; unit tests 93/93; build 0 warnings. Not opened in a browser |
| T-026 | End access on open pages when a user is deleted or stops being an admin (R-015) — check: a test with a changed user shows the open session is signed out within the check interval | todo | |
| T-027 | Security headers for Commonlyz: Content-Security-Policy, nosniff, Referrer-Policy, HSTS (R-016) — check: `PlatformTests` asserts the headers; MarketDesk keeps its own stricter policy; every module page opens without a console error | todo | after T-025 |
| T-028 | Compose file: no built-in passwords, SQL Server port on this PC only (R-017) — check: `docker compose config` fails with a clear message when a password is missing | blocked(Q-005) | owner first: production settings |
| T-029 | Rate limits for sign-in and for sending public forms and bookings (R-018) — check: a test sends more than the limit and is refused; normal use is not | todo | |
| T-030 | PDF to Word: apply the pixel limit to scanned pages and embedded pictures (R-019) — check: a docengine test with one giant page stays inside `max_pixels` | todo | |
| T-031 | Engine runner: one time limit covers writing the input and reading the output, and Linux ends leftover child processes (R-020) — check: a ProcessSandbox test on Linux with a child that keeps the pipe open ends at the time limit | todo | |
| T-032 | Kamala API answers 400, not 500, when an edit step is null or has no type (`Contracts/Requests.cs:14,40`) — check: ApiTests cases for both | todo | |
| T-033 | Expired job folders that could not be deleted are tried again (`DiskJobStore.cs:97-103`, R-021) — check: a test holds a file open, releases it, and the next pass deletes the folder | todo | |
| T-034 | Store SlotBook cancel tokens hashed, as §4 requires (`SlotBookDb.cs:50`, R-022) — check: links sent before the change still cancel; no raw token in the table | todo | needs a migration that converts existing rows |
| T-035 | Protect `main` on GitHub, then close the guard's gaps (R-023) — check: a direct push is refused by GitHub; new cases in `guard.tests.ps1` pass | blocked(Q-006) | owner first: only the owner changes the guard |
| T-036 | CI: run the MarketDesk engine tests (R-011) and pin actions to commits — check: the CI log shows 10 engine tests | blocked(Q-005) | owner first: workflow edit |
| T-037 | Kamala Studio: get pull request 2 checked by CI before it is merged — check: the fork's `ci.yml` is green on Windows and Linux | todo | Actions is enabled in the fork but has never run; pull request 2 has no checks |
| T-038 | Kamala Studio: test the installer next to Composa — check: install both, uninstall Kamala Studio, and a `.cmps` file still opens in Composa | todo | `composa.iss:68` removes the shared default on uninstall, so this is expected to fail first |
| T-039 | AppHub and README: replace the old Composa branch note with Kamala Studio (`Catalog.cs:145`) — check: AppHubTests; the page names the merged fork | todo | after pull request 2 is merged |
| T-040 | First Kamala Studio release — check: installer from the release starts on Windows, checksums match, the next version is offered as an update | blocked(Q-007) | owner first: signing and permission. After T-037, T-038 |
| T-041 | Put .NET 10.0.16 on every server that runs Commonlyz (R-009) — check: `dotnet --list-runtimes` on the server | todo | owner first: only the owner can reach the servers |
