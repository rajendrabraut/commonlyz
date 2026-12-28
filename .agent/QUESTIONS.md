# QUESTIONS

### Q-001 [BLOCKING] — May the agent push `agent/files-converter` to GitHub?      Status: RESOLVED
- Context: T-007/T-009. CLAUDE.md allows pushes only when SPEC sets `AGENT_MAY_PUSH: true`, and there is no SPEC.md. Word conversions (LibreOffice) and the Files workflow can only be verified on GitHub Actions.
- Options: A) Push the branch (no merge) — reversible, triggers CI. B) Keep it local; owner pushes.
- Recommendation: A, because CI is the only place the LibreOffice path is tested.
- If no answer: the commit stays local on `agent/files-converter`.
- Owner answer: A — "yes push it to github" (chat, 2026-11-21). Push only; merging stays with the owner.

### Q-002 [NON-BLOCKING] — Confirm D-001 (MVC frontend) and D-002 (Rust/Python/LibreOffice engines).      Status: RESOLVED
- If no answer: keep as built.
- Owner answer: confirmed as built — "Confirm all" (chat, 2026-12-04), together with D-003, D-014 and D-017.

### Q-003 [BLOCKING for delivery] — May the agent raise the Microsoft 10.0.13 packages to 10.0.16?      Status: ANSWERED
- Context: R-009. Without it the build gate and CI stay red everywhere.
- Recommendation: yes. It is a patch release of packages already in use (MIT), with no new dependency.
- If no answer: local checks run with those two warnings (NU1902, NU1903) not counted as an error, and are reported that way.
- Owner answer: "Yes, raise them" (chat, 2026-12-28).

### Q-004 [BLOCKING for T-022, T-023] — GitHub sign-in for forks, pull requests and releases      Status: ANSWERED 2026-12-28 (owner signed in)
- Context: `gh` is signed out. Forks appear publicly on the owner's account.
- Recommendation: sign in, then fork only the repos that will really be changed.
- If no answer: nothing is forked or published.
