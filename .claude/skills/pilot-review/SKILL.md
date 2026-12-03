---
name: pilot-review
description: Independent review of the current branch (or the whole repo with "repo") for security, architecture and correctness, using the security-reviewer, architecture-reviewer and verifier agents in parallel; verified findings become tasks or risks. Use before delivering, after security-sensitive changes, or when asked for a security/architecture review or audit.
argument-hint: "[branch (default) | repo | <path>]"
---

# Review: security, architecture, correctness

Scope: default = this branch's diff against its base; `repo` = whole repository audit; a path = that folder.
Rules the reviewers check: `CLAUDE.md` §4.

**Base**: the base of this branch's PR if one exists (`gh pr view --json baseRefName`); otherwise, for a branch stacked
on another unmerged branch, that branch (the nearest `agent/*` ancestor in `git log --decorate`); otherwise
`origin/main`. Use `git merge-base HEAD <base>` and pass the result to every agent, so a stacked branch is not
reviewed together with its parent.

## Steps

1. **Build the brief**: scope, the diff command (`git diff <base>...HEAD`), changed files, what the change is for
   (PLAN task ids / SPEC REQs), and the gate results already known.
2. **Launch in parallel** (one message, three Agent calls), each with that brief:
   - `security-reviewer`: OWASP / CWE review of the scope plus the Vulnerable packages gate from `CLAUDE.md` §2.
   - `architecture-reviewer`: layer and module boundaries, patterns, decisions in `.agent/DECISIONS.md`, simplicity.
   - `verifier`: runs the gates for the touched areas fresh and reports pass/fail with counts.
   For a correctness pass on the diff itself, Claude Code's built-in `/code-review` command can run alongside.
3. **Verify every finding yourself** before acting: open the cited `path:line`, confirm the failure scenario is real.
   Drop findings you cannot confirm; note them as "unconfirmed" if they are plausible and serious.
4. **Act**:
   - Confirmed bug or vulnerability in this branch's change → fix it now (it is part of the task), re-run the gate,
     note it in PROGRESS.md.
   - Real but outside the change → new `T-n` in PLAN.md (HIGH severity) or `R-n` in RISKS.md, never silently ignored.
   - Disagreement with a recorded decision → a `Q-n` for the owner.
5. **Report**: a table `severity · file:line · finding · action (fixed / T-n / R-n / dropped)`, plus the verifier's gate
   summary. Most severe first. Say plainly when nothing was found.

## Don't
- Don't let reviewer agents edit files; they report, you decide.
- Don't pad the report with style nits; skip anything an analyzer already enforces.
