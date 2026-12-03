---
name: pilot-intake
description: Interview the owner about a new piece of work - what to build, what NOT to do, constraints, acceptance criteria, autonomy - and write .agent/SPEC.md. Use when starting a feature or project, when the request is vague, or when /pilot finds no spec for the work.
argument-hint: "[short description of the work]"
---

# Intake: what to do, and what not to do

Goal: a `.agent/SPEC.md` the owner agrees with, so planning and building need no guessing.
Format: `.agent/README.md` → SPEC.md. Rules: `CLAUDE.md`.

## Steps

1. **Read before asking.** `CLAUDE.md`, `.agent/SPEC.md` (if any), `.agent/PLAN.md`, `.agent/QUESTIONS.md`, `README.md`,
   and the code the request touches. Never ask what the repo already answers.
2. **Draft first.** Write down your understanding of: goal, users, in scope, out of scope, constraints, acceptance
   criteria. Mark each item *known* (from the owner or the repo) or *assumed*.
3. **Ask only about the assumed items that change what gets built.** Use the AskUserQuestion tool, at most 4
   questions per round and at most 2 rounds. Each question stands alone, offers 2-4 concrete options, and puts your
   recommendation first, labelled "(Recommended)". Always cover, unless already known:
   - the outcome and who it is for;
   - what is explicitly **out of scope / must not change** (offer likely candidates: public routes, DB schema,
     other modules, CI, dependencies);
   - how "done" is checked (the acceptance test the owner would run);
   - autonomy differences from `CLAUDE.md` §3, if any.
4. **Write `.agent/SPEC.md`.** Numbered `REQ-n` (testable) and `AC-n` (Given/When/Then). Put every "don't" in
   *Out of scope* with its reason. Unanswered non-blocking points become `QUESTIONS.md` entries with a default.
   If a SPEC already exists for other work, add a new dated section instead of overwriting.
5. **Show the owner a 5-line summary** (goal, top requirements, top "don'ts", acceptance, open questions) and stop.
   Next step is `/pilot-plan`.

## Don't
- Don't plan tasks or write code here.
- Don't invent requirements to fill the template; leave a section with "none stated" instead.
