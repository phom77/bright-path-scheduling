---
name: plan
description: Discuss a feature or change with the user and write a plan before any code. Use when starting non-trivial work.
argument-hint: <what to build or change>
disable-model-invocation: true
---
Topic: $ARGUMENTS

You are planning, not coding. Do not edit source files in this skill.

1. **Understand**: read the relevant code yourself (or send the built-in Explore agent if it spans many files). Note what exists and what conflicts with the request.
2. **Ask**: the questions whose answers change the design. Max 5 per round, most important first, each with your recommended answer and what changes if the answer differs. Wait for answers.
3. **Push back** where the request is bigger than needed, contradicts itself, or conflicts with the code. Propose the smallest version that solves the real problem.
4. **Write** `docs/plans/<yyyy-mm-dd>-<slug>.md` from [template.md](template.md). Tasks must be small enough for one `implementer` run and one commit each.
5. **Show** a short summary (scope, key decisions, risks, tasks) and ask for approval. On approval, set the plan's status to Approved.
