# How I work with AI in this repo

I use Claude Code daily. This file explains the setup so a reviewer can see what the AI was allowed to do, and what I kept for myself.

## Roles
| Who | Model | Does | Doesn't |
|---|---|---|---|
| Me | — | Decide scope and trade-offs, approve plans, push | — |
| Main session | Opus | Discuss, ask questions, write the plan, brief and review each task, commit | Write most of the code |
| `implementer` | Sonnet | One planned task at a time: code + tests | Plan, commit, add deps, touch other files |
| `reviewer` | Opus, fresh context | Review the branch against the plan before I push | Edit anything |

## Flow
`/plan` (discussion → `docs/plans/<date>-<slug>.md`) → I approve → `/build` (one task = one reviewed commit) → `/review` → I push.

## Guard rails
| Where | What | Why |
|---|---|---|
| git `pre-commit` | `make check` (lint + tests) | Every commit in history passes. Applies to me and the AI alike |
| git `commit-msg` | `type(scope): subject`, ≤72 chars, a *why* body for feat/fix/refactor/perf | History is readable commit by commit |
| Claude `guard_bash` | Blocks force-push, `--no-verify`, `rm -r` on broad targets, `curl \| sh`; asks before push, amend, rebase, reset --hard, destructive SQL | The AI can't rewrite history or destroy work |
| Claude `protect_files` | Blocks edits to secrets, git hooks, its own settings, raw/seed data; asks for lockfiles, CI, migrations | The AI can't weaken its own guards or "fix" source data |

That's deliberately all. No auto-formatting hooks, no stop hooks: `make check` at commit time already covers them.
