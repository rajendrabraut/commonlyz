# .agent: the project's working memory

Plain Markdown files that let any session (or person) pick up the work exactly where the last one stopped.
Commands in `.claude/skills/` read and write them. Keep entries short; link to code by `path:line`.
Missing files are created from the formats below the first time a command needs them.

| File | Holds | Written by |
|---|---|---|
| `SPEC.md` | What to build and what **not** to do, constraints, acceptance criteria | `/intake` (owner answers) |
| `PLAN.md` | Requirements → tasks with status and evidence; traceability | `/plan`, `/build`, `/review` |
| `PROGRESS.md` | Dated log of what was done and how it was verified; session handoffs | `/build`, `/deliver` |
| `DECISIONS.md` | Choices made and why (D-ids). `REVIEW: yes` = owner should confirm | any |
| `QUESTIONS.md` | Questions for the owner (Q-ids), BLOCKING or not, with a default if unanswered | any |
| `RISKS.md` | Known weaknesses and follow-ups (R-ids), LOW/MEDIUM/HIGH | `/plan`, `/review` |
| `PROFILE.md` | Detected stack, versions and gate commands | `/plan`, `/doctor` |

## Formats

### SPEC.md
```markdown
# SPEC
Updated: 2026-12-03 · Source: owner via /intake

## Goal
One or two sentences: the outcome and who it is for.

## In scope (do)
- REQ-1 …   (each requirement is testable)

## Out of scope (don't)
- …         (things the agent must not build or change, and why)

## Constraints
- Tech, licensing, performance, security, deadlines.

## Acceptance criteria
- AC-1 (REQ-1): Given … when … then …

## Autonomy overrides
- Anything that differs from CLAUDE.md §3 for this piece of work (e.g. "may edit workflows").
```

### PLAN.md
```markdown
# PLAN
Spec: SPEC.md updated 2026-12-03

| ID | Task | REQ | Status | Acceptance check | Evidence |
|---|---|---|---|---|---|
| T-012 | Add X to Y | REQ-1 | todo · doing · done · blocked(Q-003) | `dotnet test --filter X` passes | commit abc123, 74 passed |
```
Tasks are small (one commit, under ~300 changed lines). Status `done` needs evidence.

### PROGRESS.md (append only)
```markdown
## 2026-12-03T10:15Z — T-012 Add X to Y — DONE
- Changed: files / areas
- Verification: command → result (counts, not adjectives). Not run: gate, because …
- Decisions: D-… · Risks: R-… · Next: T-…
```
End a session that leaves work unfinished with a `SESSION HANDOFF` entry: completed, in progress, gate state, next.

### DECISIONS.md
```markdown
### D-014 Title — REVIEW: yes|no
- Context · Decision · Alternatives rejected · Consequence. Source: owner chat / task.
```

### QUESTIONS.md
```markdown
### Q-003 [BLOCKING|NON-BLOCKING] — Question?      Status: OPEN|RESOLVED
- Context · Options (A/B) · Recommendation · If no answer: default.
- Owner answer:
```

### RISKS.md
```markdown
### R-009 [LOW|MEDIUM|HIGH] Title — OPEN|RESOLVED (T-…)
- What can go wrong, current mitigation, follow-up.
```

## Ids
Ids never get reused. Find the next one with: `grep -ho "T-[0-9]*" .agent/*.md | sort -t- -k2 -n | tail -1`.
