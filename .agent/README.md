# .agent: the project's working memory

Plain Markdown files that let any session (or person) pick up the work exactly where the last one stopped.
The `/pilot*` commands read and write them; which command writes which file is listed once, in `CLAUDE.md` §5.
Keep entries short; link to code by `path:line`. Missing files are created from the formats below when first needed.

| File | Holds |
|---|---|
| `SPEC.md` | What to build and what **not** to do, constraints, acceptance criteria (from the owner, via `/pilot-intake`) |
| `PLAN.md` | Requirements → tasks with status and evidence |
| `PROGRESS.md` | Dated log of what was done and how it was verified; session handoffs |
| `DECISIONS.md` | Choices made and why (D-ids). `REVIEW: yes` = the owner should confirm |
| `QUESTIONS.md` | Questions for the owner (Q-ids), BLOCKING or not, with a default if unanswered |
| `RISKS.md` | Known weaknesses and follow-ups (R-ids), LOW/MEDIUM/HIGH |
| `PROFILE.md` | Detected stack and versions only. Gate commands live in `CLAUDE.md` §2, nowhere else |

Ids in the examples below are placeholders (`NNN`); real ids never get reused.

## Formats

### SPEC.md
```markdown
# SPEC
Updated: <date> · Source: owner via /pilot-intake

## Goal
One or two sentences: the outcome and who it is for.

## In scope (do)
- REQ-N …   (each requirement is testable)

## Out of scope (don't)
- …         (things the agent must not build or change, and why)

## Constraints
- Tech, licensing, performance, security, deadlines.

## Acceptance criteria
- AC-N (REQ-N): Given … when … then …

## Autonomy overrides
- Anything that differs from CLAUDE.md §3 for this piece of work (e.g. "may edit workflows").
```

### PLAN.md
```markdown
| ID | Task | Status | Evidence |
|---|---|---|---|
| T-NNN | Add X to Y (REQ-N) — check: `dotnet test --filter X` passes | todo · doing · done · blocked(Q-NNN) · dropped(why) | commit abc123; 74 passed |
```
Tasks are small (one commit, under ~300 changed lines) and name their acceptance check. `done` needs evidence.
A REQ → task → test traceability table follows the tasks when there is a SPEC.

### PROGRESS.md (append only)
```markdown
## <UTC time> — T-NNN Title — DONE
- Changed: files / areas
- Verification: command → result (counts, not adjectives). Not run: gate, because …
- Decisions: D-NNN · Risks: R-NNN · Next: T-NNN
```
End a session that leaves work unfinished with a `SESSION HANDOFF` entry: completed, in progress, gate state, next.

### DECISIONS.md
```markdown
### D-NNN Title — REVIEW: yes|no
- Context · Decision · Alternatives rejected · Consequence. Source: owner chat / task.
```

### QUESTIONS.md
```markdown
### Q-NNN [BLOCKING|NON-BLOCKING] — Question?      Status: OPEN|RESOLVED
- Context · Options (A/B) · Recommendation · If no answer: default.
- Owner answer:
```

### RISKS.md
```markdown
### R-NNN [LOW|MEDIUM|HIGH] Title — OPEN|RESOLVED (T-NNN)
- What can go wrong, current mitigation, follow-up.
```

### PROFILE.md
```markdown
| Component | Stack | Version |
```
Plus package management and CI notes. No commands: those are the gates in `CLAUDE.md` §2.

## Next id
`grep -ho "T-[0-9]\+" .agent/PLAN.md .agent/PROGRESS.md | sort -t- -k2 -n | tail -1` (same for D/Q/R in their files).
