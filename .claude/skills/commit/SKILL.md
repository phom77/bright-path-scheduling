---
name: commit
description: Make one atomic commit with a message that says what and why. Use whenever committing work.
argument-hint: [optional hint about the change]
allowed-tools:
  - Bash(git status)
  - Bash(git diff *)
  - Bash(git add *)
  - Bash(git commit *)
---
1. Run `git status` and `git diff`. If the changes contain more than one logical change, stage and commit them separately (`git add <paths>`), smallest coherent unit first.
2. Stage explicit paths. Never stage secrets, generated files or unrelated edits. Never use `--amend` or `--no-verify`.
3. Message format (the commit-msg hook enforces it):

```
<type>(<optional scope>): <what, imperative, ≤72 chars>

<why: the reason or constraint behind this change, 1-3 lines>
<optional: notable trade-off or follow-up>
```
types: feat, fix, refactor, perf, test, docs, chore, build, ci. A body is required for feat, fix, refactor and perf.

4. If the pre-commit hook fails, fix the cause and commit again. Don't bypass it.
5. Show the resulting `git log --oneline -3`.
