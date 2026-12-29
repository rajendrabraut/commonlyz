STATUS: IN_PROGRESS

## 2026-11-21T18:10:00Z — T-001..T-007 Commonlyz Files M1 — DONE (local), CI pending
- Changed: engines/imgcore (Rust), engines/docengine (Python), src/Commonlyz.Files.{Domain,Application,Infrastructure,Api,Web}, tests/Commonlyz.Files.Tests, .github/workflows/files.yml, README.
- Verification:
  - `cargo test` (engines/imgcore) → 11 passed, 0 failed
  - `cargo build --release` → finished
  - `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors
  - `dotnet test tests/Commonlyz.Files.Tests -c Release` with local imgcore/docengine/model → 71 passed, 0 failed, 0 skipped.
    The 1 Word test (`Word_to_pdf_and_images`) returned early: LibreOffice not installed locally (R-001); it is enforced in CI by FILES_REQUIRE_ENGINES=1.
  - `dotnet list package --vulnerable --include-transitive` → none
  - Engine smoke scripts: imgcore 12/12, docengine 15/15
- Decisions: D-001..D-010 · Risks: R-001..R-007 · Next: T-008 browser end-to-end, T-009 CI Word run

## 2026-11-21T18:10:00Z — SESSION HANDOFF
- Completed: T-001..T-007 · In progress: none
- Gate at handoff: GREEN locally (Word path unverified locally, see R-001)
- Decisions needing review: D-001, D-002, D-003 (REVIEW: yes) · Open blocking questions: none
- Next recommended task: T-008 (run API + Web, check every tool in a browser), then confirm `Files` workflow green

## 2026-11-22T11:45:00Z (17:30 Asia/Kathmandu) — T-009 CI verification — DONE
- Changed: PR #4 opened (agent/files-converter -> main). Fix d7119a2: `.gitignore` `models/` hid `src/Commonlyz.Files.Web/Models/ToolCatalog.cs` on case-insensitive checkouts; anchored to `/models/` and committed the file.
- Verification: fresh clone `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors (failed with CS0234 before fix).
  CI on d7119a2: CI success, IIS success, Files success (71 passed, 0 skipped, LibreOffice present, Word test ran).
- Next: T-008 browser end-to-end. Merge of PR #4 is the owner's action.

## 2026-11-22T12:05:00Z (17:50 Asia/Kathmandu) — T-008 Browser end-to-end — DONE
- Ran API :5280 (local imgcore, docengine venv, ONNX model) and Web :5290; drove each tool page in the built-in browser with generated JPEG/PNG and the produced PDF.
- Results: Image to PDF (2 pages, 445 KB, 5 s); PDF to JPG / PNG (2 pages each); PDF to Word; Image to Word; Convert image; Compress (66% smaller); Resize to 640x480; Crop; Aspect ratio 1:1; Rotate; Enhance; Reduce quality (95% smaller); AI upscale 2x (320x240 to 640x480, 22 s). Resize with no size shows "Give a width, a height, or both." No console errors.
- Not covered locally: Word to PDF/JPG, DOC to DOCX (no LibreOffice; CI Files run covers them). Word pages don't warn up front when the server lacks LibreOffice (follow-up, R-008).
- Servers stopped.

## 2026-12-03 — T-011 Tool pages check server capabilities (R-008) — DONE
- Changed: `ToolCatalog` `Tool.Requires` (`imageEditing`, `aiUpscale` or a conversion `from>to`); `Tool.cshtml` `data-requires` + `#unavailable` notice; `tool.js` fetches `/v1/capabilities` on load and keeps Run disabled with the notice when the engine is missing (fails open if the check itself errors); `.notice` style; new `ToolCatalogTests` (Kamala.Web referenced from tests under alias `web`, since both hosts declare `Program`).
- Verification:
  - `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors (SDK 10.0.404)
  - `dotnet test tests/Kamala.Tests -c Release` → 72 passed, 0 failed (no local engines: engine tests return early; CI runs them)
  - Browser (API :5280, Web :5290): no engines → Word to PDF shows notice, Run stays disabled with a file selected; stub reporting `word>pdf` only → Word to PDF enabled, Compress image disabled; API unreachable → page stays usable. No console errors.
- Not run: `tests/Commonlyz.Tests` (needs Docker or SQL Server; no Kamala change touches it).

## 2026-12-03 — T-013 Project automation — DONE (branch agent/project-automation, stacked on agent/files-converter)
- Changed: `CLAUDE.md`, `.agent/README.md` (state formats), `.claude/skills/pilot{,-intake,-status,-plan,-build,-review,-deliver,-doctor}`, `.claude/agents/{security-reviewer,architecture-reviewer,verifier}.md`, `.claude/hooks/guard.ps1` + `guard.tests.ps1`, `.claude/settings.json` (permissions, hook).
- Verification: `pwsh .claude/hooks/guard.tests.ps1` → 39/39 (deny: merge, push main, force, --no-verify, commit on main; ask: installs, recursive deletes, reset --hard, rebase, workflow/props/.env/guard edits; allow: normal git, gates, build-output deletes). Template `install.ps1` into a fresh repo → 16 files; re-run → 0 added, 16 kept, existing CLAUDE.md untouched. Skills and agents load in Claude Code (listed after reload).
- Not run: a full `/pilot` loop on a real task (first use will be the test).
- Decisions: D-014, D-015 · Next: owner reviews D-014; try `/pilot-status`.

## 2026-12-03 — T-012 Dependency scripts — DONE (commit a62b40d, branch agent/files-converter)
- Changed: `eng/doctor.ps1` (read-only dependency check, `-Json`), `eng/kamala.ps1` (`setup` / `test` / `run`), README "Run locally".
- Verification: `pwsh eng/kamala.ps1 setup` on a bare Windows 11 PC installed Rust (GNU toolchain), Python 3.13, the hash-pinned venv, the SHA-256-checked model, LibreOffice and gh. `pwsh eng/kamala.ps1 test -RequireEngines` → cargo 11 passed; Kamala.Tests 72 passed, 0 skipped (Word conversions and AI upscale exercised locally for the first time).

## 2026-12-03 — T-014 Review fixes — DONE
- Reviews: security-reviewer and architecture-reviewer on 17e8541..HEAD (re-run at the owner's request).
- Security (fixed): guard bypasses — branch switched earlier in a chained command (`git switch main && git commit`), `cd`/`git -C` into another repo, quoted / `heads/` / `HEAD` push refspecs, bundled `-fu`/`-uf` and quoted `+` force pushes, git global options (`--no-pager`) and `env`/`timeout` wrappers, absolute Git Bash paths dropped from delete checks, `commit -n` / `core.hooksPath`, `--no-verify` false positives in commit messages, dependency adds (`dotnet add package`, `cargo add`, `pip install`, `npm install <pkg>`), `git branch -f`. `guard.ps1` now tracks the directory and branch through each step of a chained command. `guard.tests.ps1` → 75/75 (36 new regression cases).
- Architecture (fixed): project facts removed from generic skills/agents; review/verify base follows the PR base or the parent branch of a stacked branch; one "who writes what" table (CLAUDE.md §5, now accurate); `.agent/README.md` uses `pilot-` names and placeholder ids; PROFILE.md holds no commands and no stale names; convert-image requires `image>png` (a key the API reports); README lists the `Files:Engines:*` settings; D-015 marked REVIEW: no; D-016 records the test→Web reference.
- Accepted, not changed: duplicated discovery helpers in doctor.ps1 and kamala.ps1 (two scripts; a shared module would cost more than it saves).
- Verification: `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors. Kamala catalog tests → 2/2 passed. `pwsh .claude/hooks/guard.tests.ps1` → 75/75. Template copy matches the repo's generic files.
- Not run: Commonlyz tests. Docker was repaired (WSL reinstalled), but the Docker engine stopped partway through the run, so all 71 failures were container-start errors, not test results. CI covers this gate.
- Pushed: agent/files-converter (a62b40d), agent/project-automation. PR not opened: `gh` is not logged in on this PC.

## 2026-12-04 — T-015 Confine engine processes (R-002) — DONE
- Changed: `src/Kamala.Infrastructure/Processes/EngineSandbox.cs` (new), `ProcessRunner.cs` (confine after start, fail closed, end leftover processes with the run), `EngineOptions.MaxProcessMemoryMb` (default 4096), `tests/Kamala.Tests/Unit/ProcessSandboxTests.cs` (3 tests), README Security, RISKS R-002 narrowed, D-017.
- Verification: sandbox tests against the old runner → 2 failed (512 MB allocation succeeded; a child process outlived the run); with the change → 3/3. `pwsh eng/kamala.ps1 test -RequireEngines` → cargo 11 passed; Kamala.Tests 75 passed, 0 skipped (Word, PDF, image and upscale engines all ran inside the Job Object). `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors.
- Not run locally: the Linux rlimit test (`Engine_cannot_write_core_dumps_or_huge_files`) returns early on Windows; the `kamala` workflow runs it on ubuntu with FILES_REQUIRE_ENGINES=1.
- Found on the way: before this change an engine's leftover child held the output pipe open, so a run hung until its timeout; the run now ends its leftovers (Windows).
- Decisions: D-017 (REVIEW: yes) · Risks: R-002 narrowed, still open (separate identity needs a Kamala deployment) · Next: owner review of D-017.

## 2026-12-04 — T-016 Doctor reports the real environment — DONE
- Found by a /pilot-status sweep: `eng/doctor.ps1` said the .NET 10 SDK was MISSING (exit 1) although every build used it. It prepended `~/.dotnet` and then `Program Files/dotnet` (SDK 8 only), so the older one won. It also called Docker "ok" with the engine stopped (the cause of the failed DB-test run on 2026-12-03) and `gh` "ok" while logged out (why PRs had to be opened by hand).
- Changed: doctor picks the first dotnet that has an SDK 10; Docker is ok only when `docker info` answers; gh only when `gh auth status` passes; each fix line matches the state (start Docker Desktop / gh auth login, not reinstall). `eng/kamala.ps1` always puts `~/.dotnet` first (same SDK 8 shadowing when it was already on PATH but later).
- Verification: with PATH = Program Files dotnet (8.0.428) before ~/.dotnet: `dotnet --version` → 8.0.428; kamala.ps1's logic → 10.0.404; doctor → ".NET 10 SDK ok 10.0.404". Doctor on this PC: 8 ok; Docker (engine stopped), gh (logged out), LocalDB, .env missing, all optional; exit 0.

## 2026-12-22 — T-017 Kamala workflow survives a stalled package download — DONE
- Found: Kamala run 48105384539 on `main` (852962f, 2026-12-08) sat in "Install LibreOffice" for 1660 s until the 30-minute job limit cancelled it; tests never started. The same step took 15–40 s in the eight earlier successful runs, and the same tree passed on PR #6. The log was not readable (no GitHub login here), so the exact cause of the stall is unknown.
- Changed: `.github/workflows/kamala.yml` (owner approved in chat, "Yes, harden it"): downloads are cut off (60 s update, 120 s download) and tried 3 times; the install then runs from the downloaded packages and is never killed mid-way; the step is limited to 10 minutes.
- Verification: the step's script, extracted from the workflow, against a fake apt-get with shortened limits: 0 stalls → exit 0; 2 stalls → exit 0 on try 3; 3 stalls → exit 1, install never started. Not run locally: the workflow itself; it runs on the pull request.
- Merged since the last entry: PRs #4, #5, #6 into `main` (852962f, pushed by the owner 2026-12-08).

## 2026-12-28 — T-019, T-020, T-021 Outside apps in Commonlyz — DONE locally, CI pending
- Changed: new modules UploadCheck, MarketDesk and AppHub with their tests; THIRD-PARTY-NOTICES.md ships with the published app; smoke test covers 18 modules.
- Independent review (security, architecture): both FAIL, all findings fixed. Orders that fill at once are checked at the price they fill at; every
  fill pays the spread; a mistyped stop loss is refused instead of ignored; prices follow the clock, so a reload no longer replays a known market;
  odd saved drawings cannot stop the page; "do not use" apps have no outside link.
- Found in Edge: MarketDesk's order panel was cut off, AppHub cards were misaligned, a white scrollbar. Fixed. The test host did not serve the
  modules' files, which would have failed in CI. Fixed in `AppFactory.cs`.
- Verification: unit tests → 67/67. `node --test tests/MarketDesk/engine.test.mjs` → 10/10. Page tests on SQLite → 64/65; the failing one
  (`Every_module_reports_dashboard_stats`) uses a SQL Server date function in TimeTrack that SQLite lacks. Edge 159: all 15 app pages, a full
  UploadCheck run with a stale second tab, MarketDesk orders and layout.
- Build: 0 errors, but RED as the gate defines it: NU1902/NU1903 (R-009) were let through on the command line only.
- Not run: tests on SQL Server (R-013), Kamala tests (not touched), Docker image build, a second review of the fixes.
- Next: Q-003 (package update), Q-004 (GitHub sign-in), then the PR.

## 2026-12-28 — T-024 Microsoft packages to 10.0.16 (R-009) — DONE
- Changed: `Directory.Packages.props` (12 packages) and `.config/dotnet-tools.json` (dotnet-ef), 10.0.13 → 10.0.16. Owner approved in chat (Q-003).
- Verification: `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors, no exceptions. `dotnet list package --vulnerable
  --include-transitive` → none in 27 projects. Unit 67/67, engine 10/10, pages on SQLite 64/65 (same SQLite-only gap).
- Not run locally: SQL Server tests and Kamala tests; CI runs both on the pull request.

## 2026-12-28 — Pull request #7 opened; owner's new working rules (D-019)
- https://github.com/rajendrabraut/commonlyz/pull/7 — on commit 67fb0e8 all four checks passed: build-test (SQL Server tests), iis, kamala, image.
- Changed: `CLAUDE.md` §3, new `AGENTS.md`, D-019 and the pilot skills: routine GitHub work and green merges without asking, outside code vetted first.
- Not done: merging. The deny rule and the guard hook still block it, and only the owner lifts those.

## 2026-12-28 — T-022 Composa security fixes in the owner's fork — PR OPEN, release not started
- https://github.com/rajendrabraut/Composa/pull/1 (branch `agent/security-fixes`): R-012 items 1-6. The crafted-file and network-path tests failed on
  the old code first (one ended the test process with a stack overflow).
- Verification on Windows: core tests → 399/399; app tests → 281/282, the one failure (a 20 s wait for a model on a PC short of memory) passed 3/3 when repeated; `composa.exe` opened a picture and closed with exit code 0;
  vulnerability scan of 4 projects → none.
- Changed here: AppHub's Composa page names the fixed copy; Q-004 answered.
- Not run: the Linux ImageMagick command-line path (ImageMagick is not installed here); the fork's CI (GitHub leaves Actions off in new forks).
- Next: own name, icons and app id for the fork, then a signed or clearly unsigned first release (owner decides).

## 2026-12-29 — Merged
- Commonlyz pull request 7 (merge commit f0b1fd4) and Composa pull request 1, both with the owner's go-ahead.
- The owner set merging to "ask"; `guard.tests.ps1` and `CLAUDE.md` now say the same.

## 2026-12-29 — Review of everything so far, remaining work listed — DONE
- Changed: `.agent/*` only. New: T-025 to T-041, R-014 to R-023, Q-005 to Q-010. Corrected: T-019 to T-023 and R-012, which were out of date.
- Read in full: UploadCheck, AppHub, the guard, the engine sandbox and runner, docengine, Kamala's API. MarketDesk except about 50 lines of its drawing code.
  Sampled: sign-in, user admin, TeamWiki, DailyJournal, ClientCollect, FormFlow, SlotBook, PixelSqueeze, the redirects, workflows, compose, IIS script.
  Kamala Studio: pull request 1 and the rename (pull request 2), read only.
- No security problem found in UploadCheck, AppHub or what was read of MarketDesk. No module references another; no page uses a DbContext; every module's
  admin pages need sign-in; no secrets found in the source.
- Verification: `guard.tests.ps1` → 75/75. `node --test tests/MarketDesk/engine.test.mjs` → 10/10. R-014 confirmed with a small check outside the app.
  GitHub: pull requests 7 and 8 and `main` are green. Kamala Studio: no old name left where a user sees it, except credits.
- Not run: builds, .NET, Kamala and Rust tests, the package scan, Docker, and the Kamala Studio installer, because the PC was short of memory while another
  session was building. R-015, R-018, R-020 and R-021 come from reading the code. Not read: the Rust engine and Kamala's web scripts.
- Next: T-025. Owner: Q-005 to Q-008.

## 2026-12-29 — T-025 Safe formatted text (R-014) — DONE
- Changed: `src/Commonlyz.Core/Markdown.cs`, `tests/Commonlyz.Tests/Unit/CoreTests.cs`. Two Markdown add-ons are off (custom attributes, embedded video); link
  and image addresses are checked against an allow-list. A third route, in the video add-on, was found while fixing.
- Behaviour change: `{.class}` marks show as plain text, and a video written as an image is no longer a player.
- Verification: new tests on the old code → 14 failed; with the fix → unit tests 93/93. `dotnet build Commonlyz.slnx -c Release` → 0 warnings, 0 errors.
- Not run locally: database and page tests (no Docker; CI runs them), Kamala tests (not touched), a look in the browser.
- Next: T-026.
