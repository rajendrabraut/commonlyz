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

### Q-005 [BLOCKING for T-028, T-036] — May the agent change the compose file and the CI workflow?      Status: OPEN
- Context: R-017, R-011. Both are "ask first" files. The compose change makes it stop when no password is set; the CI change adds one Node test step and pins actions.
- Options: A) both. B) only one of them.
- Recommendation: A.
- If no answer: neither is changed.
- Owner answer:

### Q-006 [BLOCKING for T-035] — Turn on branch protection for `main`, and allow the guard to be tightened?      Status: OPEN
- Context: R-023. Protection is a setting on the owner's GitHub account. The guard changes would only add rules, never remove one.
- Options: A) protection and guard rules. B) protection only.
- Recommendation: A. Protection matters most, because it works even when the guard does not.
- If no answer: both stay as they are.
- Owner answer:

### Q-007 [BLOCKING for T-040] — How should the first Kamala Studio release go out?      Status: OPEN
- Context: R-012. There is no code signing certificate, so Windows will warn about an unknown publisher. Some files are used "by permission" of Lolly's makers.
- Options: A) release unsigned and say so clearly. B) buy a certificate first.
- Recommendation: A for your own use now, B before giving it to others. Either way, get the Lolly permission in writing or leave those files out.
- If no answer: nothing is released.
- Owner answer:

### Q-008 [BLOCKING for T-023] — Which of the five other apps should be fixed, if any?      Status: OPEN
- Context: GenOffice, Concat, Anarlog, Vibe-Trading and Pascal Editor are large. Each fork must also be kept up to date. Concat is AGPL, so a changed copy
  must stay open source. Pascal Editor also needs its unlicensed pictures and sounds replaced.
- Options: A) none now, use them as AppHub describes. B) name the ones you will really use.
- Recommendation: B with one app at most, after T-025 to T-029.
- If no answer: none is forked.
- Owner answer:

### Q-009 [NON-BLOCKING] — Confirm D-018 (adapt the safe apps, list the rest in AppHub)?      Status: OPEN
- Recommendation: yes, it is built and merged that way.
- If no answer: keep as built.
- Owner answer:

### Q-010 [NON-BLOCKING] — May the agent tell the original makers about the problems found in their apps?      Status: OPEN
- Context: the original Composa still has the problems that are fixed in the fork, and `RISKS.md` and the fork describe them in public. Its private reporting is off.
- Recommendation: yes, offer Composa's maker the fixes from pull request 1. The agent drafts, the owner sends.
- If no answer: nobody is contacted.
- Owner answer:
