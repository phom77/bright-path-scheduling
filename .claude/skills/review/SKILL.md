---
name: review
description: Independent review of the current branch against its plan, by a reviewer subagent with a fresh context.
argument-hint: [base ref, default main]
disable-model-invocation: true
context: fork
agent: reviewer
background: false
---
Review the commits on this branch since `$ARGUMENTS` (if empty: `main`, or the root commit if there is no other branch).

The plan is the newest Approved or Done file in `docs/plans/` that these commits reference; read it first.
