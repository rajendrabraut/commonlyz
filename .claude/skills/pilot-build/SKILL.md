---
name: pilot-build
description: Implement the next task(s) from .agent/PLAN.md on an agent/* branch - test first, smallest change, run the gates, record evidence, commit. Use when the owner says build/implement/execute/do the next task, or from /pilot.
argument-hint: "[T-id | all]"
---

# Build: implement, verify, commit

Rules and gates: `CLAUDE.md` (§2 gates, §3 autonomy, §4 engineering rules, §6 definition of done).

## Before the first task
1. Pick the task: the argument, else the first `doing` task, else the first `todo` whose dependencies are `done`.
   `all` = keep going through the plan until done or blocked. No plan → run `/pilot-plan` first (a one-line fix may
   skip planning: add a one-row task to PLAN.md and continue).
2. Branch: if on `main` or an unrelated branch, `git switch -c agent/<slug>` from the right base (usually
   `origin/main`; a stacked branch when the work depends on an unmerged one, and say so). Never commit on `main`.
3. `git status` must be clean of unrelated changes; if not, stop and ask what to do with them.

## Per task
1. Mark it `doing` in PLAN.md.
2. **Test first** for behavior: write the test, run it, see it fail for the right reason. (Docs/config-only tasks: skip.)
3. Implement the smallest change that passes, following the folder's existing patterns and the architecture rules.
4. **Gates**: every gate in `CLAUDE.md` §2 whose "Run when" matches the files you changed (build always, with 0
   warnings). A gate whose "Needs" are missing is reported "not run, because …", never as passed.
   Red gate → diagnose the root cause (read the error, form one hypothesis, test it). Three honest failed attempts →
   stop, record what was tried in PROGRESS.md, and ask.
5. **Self-check the diff** (`git diff`): nothing outside the task, no debug code, no secrets, no weakened test, README
   updated if behavior a user sees changed.
6. **Record**: PLAN.md status `done` + evidence; PROGRESS.md entry (changed, verification with counts, not run + why,
   decisions, risks, next). New follow-ups → PLAN/RISKS, not TODO comments.
7. **Commit** with a message that says what and why, prefixed with the task id (`T-015: …`), ending with the
   attribution line the session's instructions give.

## After the last task
- For anything that touched security-sensitive code (uploads, auth, SQL, process execution, file paths) or more than
  one layer, run `/pilot-review` before delivering.
- Leaving work unfinished → append a SESSION HANDOFF to PROGRESS.md.
- Report: tasks done (with evidence), gates not run, what is next. Next step is usually `/pilot-review` then
  `/pilot-deliver`.
