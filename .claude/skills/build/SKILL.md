---
name: build
description: Implement an approved plan. The main session orchestrates; the implementer subagent (Sonnet) writes each task; each reviewed task becomes one commit.
argument-hint: [plan path] [task ids, e.g. T1-T3]
disable-model-invocation: true
---
Arguments: $ARGUMENTS (plan path defaults to the newest Approved file in `docs/plans/`; tasks default to all unchecked ones).

If the plan isn't Approved, stop and say so.

For each task, in order:
1. **Brief** the `implementer` subagent with everything it needs and nothing it doesn't: plan path, task text, its acceptance criteria, the files and patterns to follow, what is off-limits.
2. **Review** its report and the real diff (`git diff`). You are accountable for the result: check it against the plan, the design and the invariants. Send it back with specific corrections, or fix small issues yourself.
3. **Verify** `make check` passes.
4. **Commit** using the `commit` skill: one task = one commit. Tick the task in the plan file in the same commit.

Rules:
- Never widen scope. If the plan is wrong, stop and propose a plan change.
- Independent tasks touching different files may run in parallel; anything else runs in order.
- Don't push.

Finish with: commits made, test status, deviations from the plan, then suggest `/review`.
