# PROFILE

Detected 2026-11-21 from manifests (`Commonlyz.slnx`, `*.csproj`, `Directory.Packages.props`, `engines/imgcore/Cargo.toml`,
`engines/docengine/requirements.txt`, `.github/workflows/*.yml`).

| Component | Stack | Version |
|---|---|---|
| Commonlyz platform (existing) | ASP.NET Core 10 Blazor, EF Core 10, SQL Server 2022 | net10.0 |
| Kamala API | ASP.NET Core 10 minimal API | net10.0 |
| Kamala Web | ASP.NET Core 10 MVC | net10.0 |
| imgcore engine | Rust 2021 edition, stable toolchain (local: x86_64-pc-windows-gnu) | image 0.25.10, fast_image_resize 6.1.0 |
| docengine engine | Python | 3.13 (venv, hash-pinned) |
| Word conversion | LibreOffice headless | distro/installed version |

- Package management: NuGet central versions (`Directory.Packages.props`, transitive pinning on), Cargo with `Cargo.lock`, pip `--require-hashes`.
- Analyzers: `TreatWarningsAsErrors`, `AnalysisLevel=latest-default`, `EnforceCodeStyleInBuild` (Directory.Build.props). Baseline warnings: 0.
- CI: GitHub Actions `ci.yml` (build + all tests + Docker image), `iis.yml` (IIS on Windows), `kamala.yml` (Kamala with real engines).
- Spec: no `.agent/SPEC.md` exists. Requirements come from the owner's chat requests (see PLAN.md).

## Commands
The gates (commands, when to run them, what they need) are in `CLAUDE.md` §2; this file lists stack and versions only.

Local engines (from `pwsh eng/kamala.ps1 setup`) live in git-ignored folders of the repo: `engines/imgcore/target`,
`.venv-docengine`, `models/`. Rust uses the `x86_64-pc-windows-gnu` toolchain (no Visual Studio needed).
