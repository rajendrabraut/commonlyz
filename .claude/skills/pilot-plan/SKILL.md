---
name: pilot-plan
description: Turn .agent/SPEC.md or a stated request into a plan of small, verifiable tasks in .agent/PLAN.md, recording decisions, risks and questions. Use after /pilot-intake, when the owner asks for a plan, or before building anything larger than one small change.
argument-hint: "[request, or empty to plan from SPEC.md]"
---

# Plan: small tasks, each with a check

Inputs: the argument, else `.agent/SPEC.md`. Rules: `CLAUDE.md`. Formats: `.agent/README.md`.
No SPEC and a vague request → run `/pilot-intake` first. A clear one-line request needs no SPEC.

## Steps

1. **Understand the ground.** Read the code the work touches; find the existing pattern to copy (a sibling module,
   endpoint, test). For a broad search use an Explore subagent and keep only its conclusions.
2. **Profile.** If `.agent/PROFILE.md` is missing or stale (stack or gate commands changed), refresh it from the
   manifests (solution/project files, package manifests and lock files, CI workflows). If `CLAUDE.md` still has
   `<!-- fill: … -->` placeholders (a freshly installed template), fill §1 (map), §2 (gates with "Run when" and
   "Needs") and §4 (rules the code visibly follows) from what you found, mark guesses with "(check)", and show the
   owner the diff before continuing.
3. **Decide.** For each real choice (library, layer, data model, API shape) record a `D-n` with alternatives and why.
   Mark `REVIEW: yes` when the owner should confirm. Prefer what the repo already does.
4. **Split into tasks.** Each task: one commit, ideally under ~300 changed lines, has an acceptance check that a command
   can prove (a named test, a curl, a build). Order by dependency; put the riskiest unknown first. Map each to its REQ.
   Include tests, README/docs, and migrations as explicit tasks or parts of tasks. Note which tasks are independent
   (can run in parallel).
5. **Risks and questions.** Security, data loss, performance, licensing, breaking public routes or schema → `R-n`.
   Anything only the owner can decide → `Q-n`; BLOCKING only if no safe default exists.
6. **Write** `PLAN.md` (tasks table + REQ → task → test traceability), and the D/R/Q entries. Never renumber or delete
   old ids; mark superseded tasks `dropped (why)`.
7. **Report**: task list (id, one line, check), decisions needing review, blocking questions. If nothing blocks,
   next step is `/pilot-build`.

## Don't
- Don't write production code here.
- Don't plan work the SPEC puts out of scope; if it seems necessary, raise a question instead.
