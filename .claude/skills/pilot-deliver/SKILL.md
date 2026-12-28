---
name: pilot-deliver
description: Ship the current agent/* branch for review - final gates, push the branch, open or update the pull request with a summary built from .agent/PROGRESS.md, then read CI; merge when CLAUDE.md §3 allows it. Use when work is ready for review or the owner says push / open a PR / deliver.
argument-hint: "[base branch, default main]"
---

# Deliver: push, open the PR, merge when allowed

Autonomy (`CLAUDE.md` §3): pushing your own `agent/*` branch and opening a PR is allowed; merging
only under the conditions there.

## Steps

1. **Preconditions**: on an `agent/*` branch (else stop and ask); working tree clean; every PLAN task in this branch is
   `done` with evidence or explicitly listed as left out.
2. **Final gates**: build with 0 warnings + the test gates for the touched areas. Any red → back to `/pilot-build`.
3. **Push**: `git push -u origin <branch>` (no force). If the push needs a sign-in, say so and wait.
4. **PR**: if `gh` is installed and signed in, `gh pr create` (or `gh pr edit` when one exists) against the base
   (default `main`; a stacked branch targets the branch it builds on, and the body says so). Body:
   - **Summary**: what and why, in 2-4 bullets, with task / REQ ids.
   - **Verification**: gates run with counts; gates not run and why.
   - **Decisions to review** (D-ids with `REVIEW: yes`), **risks** added, **follow-ups**.
   - End with the attribution line the session's instructions give.
   Without `gh`: print the compare URL `https://github.com/<owner>/<repo>/compare/<base>...<branch>?expand=1` and the
   body, and tell the owner `gh auth login` would let the agent open PRs itself.
5. **CI**: read the checks once (`gh pr checks`). Report state; do not poll in a loop. Failures → diagnose and fix on the
   branch (back to `/pilot-build`), never by weakening tests or workflows.
6. **Record**: PROGRESS.md entry with the PR link and CI state. If `CLAUDE.md` §3 allows the merge,
   merge and report it; otherwise tell the owner the PR is ready for them to merge.
