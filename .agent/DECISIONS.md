# DECISIONS

### D-001 Frontend: ASP.NET Core MVC, not MAUI — REVIEW: confirmed by owner 2026-12-04
- Context: owner allowed MVC or MAUI. An ilovepdf-style service is used in browsers on any device.
- Decision: MVC website; the browser calls the API directly (CORS allowlist / same-origin under IIS).
- Alternatives: MAUI (per-platform installs, still needs the API). Consequence: MAUI can be added later on the same API.

### D-002 Engines per job — REVIEW: confirmed by owner 2026-12-04
- Rust `imgcore` for pixel work: pure-Rust codecs are memory-safe on untrusted uploads; SIMD resize.
- Python `docengine` for documents: best permissive ecosystem (pypdfium2 Apache/BSD, pdfminer.six MIT, python-docx MIT, onnxruntime MIT).
- LibreOffice (MPL-2.0) for Word input: no permissive pure-.NET DOCX renderer (DocSharp.Renderer depends on QuestPDF, commercial terms).
- Rejected: PyMuPDF / pdf2docx (AGPL, unsafe for a hosted service), Ghostscript (AGPL), libimagequant (GPL).

### D-003 Clean Architecture split — REVIEW: confirmed by owner 2026-12-04
- Domain / Application / Infrastructure / Api / Web projects. Ports in Application, one adapter per port.
- Conversions are `IConversionRoute` strategies (open/closed: new conversion = new class).

### D-004 Engines as separate processes
- One process per job, JSON over stdin/stdout, stripped environment, timeout kills process tree, global concurrency gate.
- Consequence: crash isolation and a hard boundary between untrusted parsing and the API process; ~100-500 ms startup per Python job.

### D-005 AI upscale model
- Real-ESRGAN general x4v3 ONNX (BSD-3), from Hugging Face `jonathanst29/tinier-upscale-models` at commit 899dc1e, SHA-256 924EBAD6…DF8D5 pinned and verified at startup.
- Third-party export of the official weights; hash pin makes substitution detectable.

### D-006 Storage and retention
- Results on disk per job, 128-bit random ids, 30 min retention, uploads deleted on publish, work dir wiped on start only if it carries the marker file.

### D-007 Repo moved out of OneDrive (local only)
- OneDrive placeholders and sync locks broke reads and cargo writes. Work continued in `C:\Users\rajen\Downloads\DONDAI\Beyond\Commonizty\commonlyz`.

### D-008 Test fix: palette PNG test uses a gradient
- The first version used random noise, where a 256-colour palette cannot be smaller than truecolour PNG. Changed to a photo-like gradient, which is what the feature targets.

### D-009 Push `agent/files-converter` to origin
- Source: owner answer Q-001 (A). Push the agent branch only; no merge to `main`.

### D-010 Smart PNG falls back to lossless when the palette is not smaller
- Found by T-001's tests: smooth gradients compress better as truecolour. `lossy_png` now returns the smaller of palette and lossless, so it can never grow a file.

### D-011 Correction to D-008
- The final palette test uses flat colour regions with xorshift noise (photo-like), plus a separate gradient test asserting smart PNG never grows a file (D-010).

### D-012 Rename Commonlyz Files to Kamala
- Source: owner chat 2026-11-22 ("renamed this to Kamala"; chose brand + code). Projects/namespaces Commonlyz.Files.* -> Kamala.*, workflow files.yml -> kamala.yml, UI brand, work-dir marker .kamala. Other Commonlyz apps unchanged. Config sections (Files:*) and FILES_* env vars kept so deployments don't break.
- Workflow edited despite 9.2 because the owner asked for this CI and the rename breaks its paths otherwise.

### D-013 Android app: .NET MAUI
- Source: owner chat 2026-11-22 ("use dotnet maui ... wholly in dotnet technologies"; no Expo). Calls the same /v1 API. Rust/Python engines stay server-side (owner allowed them earlier); flagged for confirmation.


### D-014 Project automation ("pilot") — REVIEW: confirmed by owner 2026-12-04
- Source: owner chat 2026-12-03 ("automate my project: ask what to do / not do, plan, execute, implement, what is remaining, security, architecture").
- Decision: rules in `CLAUDE.md` (autonomy, gates with "Run when", architecture + security rules), state in `.agent/`, eight `/pilot*` skills, three read-only reviewer agents (security, architecture, verifier), and a PreToolUse guard hook that enforces the "never" rules in code.
- Autonomy (owner's choice): commit, push `agent/*` branches and open PRs without asking; never merge, push main or force-push. (Merging: changed by D-019.)
- Skills and agents hold no project facts: everything project-specific is in `CLAUDE.md`, so the same files work in any repo via `~/.claude/templates/pilot/install.ps1` (owner chose "repo + reusable template").
- Alternatives: one big prompt (no enforcement, drifts); separate plugin (more moving parts for one owner).

### D-015 Command names use a `pilot-` prefix — REVIEW: no
- `/status`, `/plan`, `/review` and `/doctor` are Claude Code built-ins; prefixed names avoid shadowing them.

### D-016 Kamala.Tests may reference Kamala.Web — REVIEW: no
- Source: architecture review of T-011. `ToolCatalogTests` checks the Web catalog against the API's real `/v1/capabilities` (a Web↔Api contract test), so the test project references Kamala.Web under `extern alias web` (both hosts declare `Program`). Production layering is unchanged: Kamala.Web still references no project.
- Consequence: Kamala.Web's `appsettings.json` is copied over the Api's in the test output folder. Harmless today (the test host's content root is `src/Kamala.Api`); tests must not read configuration from the output folder.

### D-017 Engine confinement without new dependencies — REVIEW: confirmed by owner 2026-12-04
- Source: owner chat 2026-12-03 ("do this task here: Sandbox Kamala engines (R-002)").
- Context: Kamala has no deployment yet (the Dockerfile and IIS scripts deploy Commonlyz only), so there is no service
  identity or container to build an isolation design around. Engines run on Windows (dev) and Linux (CI).
- Decision: `ProcessRunner` confines every engine run with OS-enforced limits, no new packages or installed tools:
  Windows: a Job Object per run (per-process memory cap, at most 16 processes, no breakaway, kill-on-close so no engine
  outlives its run or the API, crash dialogs/dumps off, no desktop/clipboard/global-atom access).
  Linux: kernel resource limits on the engine process (memory via RLIMIT_DATA, 2 GiB max file size, no core dumps).
  Confinement failure fails the run (fail closed). Cap: `Files:Engines:MaxProcessMemoryMb` (default 4096).
- Not covered (R-002 stays open, narrowed): engines still run as the API's user, so a decoder exploit can read what
  that user can read. Closing it needs a separate identity (AppContainer / low-privilege account on Windows; a
  non-root container or bubblewrap namespace on Linux), which depends on how Kamala will be deployed.
- Alternatives rejected for now: CreateProcessAsUser with a restricted/low-integrity token (large P/Invoke surface,
  LibreOffice breaks under Low IL); bubblewrap (an installed tool, plus Ubuntu 24.04 restricts user namespaces).

### D-018 — Outside repos: re-implement or adapt the safe ones, catalogue the rest (2026-12-23)      REVIEW: yes
- Context: the owner asked for 14 GitHub repos to be made safe and integrated. Only two are small, permissively licensed and web-based.
  The others are large apps in other stacks, desktop programs, or carry licences CLAUDE.md §3 forbids (AGPL, noncommercial, none).
- Decision: OpenTick becomes the MarketDesk module (browser files only, live exchange feed removed) and YT-Channel-Saver becomes
  UploadCheck. Every repo gets an AppHub page with its verdict, licence, findings and safe-use steps. AppHub never downloads, runs or embeds them;
  an administrator can add a link to their own copy, except for apps marked "do not use".
- MarketDesk runs in a same-origin frame with its own strict Content-Security-Policy, so its drawings persist and nothing can connect out.
- Rejected: copying whole repos into the solution (licences, thousands of unreviewed packages); iframes to outside sites (new third-party origins, §4);
  live prices from an exchange (same rule, and simulated prices are enough for practice).

### D-019 — The agent handles GitHub routine work, merges included, and vets outside code (2026-12-28)      REVIEW: no
- Source: owner chat 2026-12-28 ("small task like pull, push, merge and other github thing you handle yourself, you just tell me";
  "first check if that github link contains any security risk ... try to resolve them and notify, then to proceed or not").
- Decision: `CLAUDE.md` §3 and `AGENTS.md`. Merges only through a pull request with green checks; direct pushes to `main` and force-pushes stay forbidden.
- Open: the deny rule in `.claude/settings.json` and the check in `guard.ps1` still block merging. An agent does not loosen its own guard, so the owner removes them.
