---
name: pilot-doctor
description: Check the development environment (SDKs, engines, databases, CLIs) against what this repo's gates need, explain what each missing piece blocks, and offer the setup command. Read-only unless the owner approves an install. Use for "what is missing", "set up my machine", or when a gate cannot run.
---

# Doctor: what this machine is missing

1. Run the Environment gate from `CLAUDE.md` §2 (its machine-readable form, if it has one). If the repo has none, check the
   tools every §2 gate "Needs" with `Get-Command` / `--version`. Never execute `python.exe` / `python3.exe` from a
   `WindowsApps` folder: those are Microsoft Store stubs.
2. Report a short table: item · present/missing · what it blocks (which gate, which feature) · how to get it.
   Required items first.
3. Offer the fix, do not run it: installing software is an "Ask first" action (`CLAUDE.md` §3). With the owner's yes,
   run the setup command `CLAUDE.md` §2 names, then the doctor again, and show the difference.
4. Name what only the owner can do: admin/UAC prompts, `gh auth login`, first start of Docker Desktop, passwords in
   `.env`.
5. If the environment gate script itself is missing and the project has several external dependencies, propose
   adding one (a task via `/pilot-plan`).
