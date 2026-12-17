# <Project name>

<One sentence: what this is and who uses it.>

## Commands
- `make setup`: install git hooks + dependencies (run once after cloning)
- `make check`: lint + tests; must pass before every commit (the pre-commit hook runs it)
- `make run`: start locally

## Stack & layout
- <language / framework / database>
- `src/`: <…> · `tests/`: <…> · `docs/plans/`: one plan per feature

## Project facts Claude must respect
- <e.g. "today" is pinned to YYYY-MM-DD; never use the real clock>
- <e.g. data/seed/ is the raw export: never edit it; report bad rows instead of fixing them>

## How we work
- Roles: the main session (Opus) discusses with me, plans, briefs, reviews and commits. The `implementer` subagent (Sonnet) writes one task at a time. The `reviewer` subagent (Opus, fresh context) reviews before I push.
- Flow: `/plan` → I approve → `/build` → `/review` → I push.
- Small changes can skip `/plan`, but still go through tests and `/commit`.
- One logical change per commit; the message says what and why. Never amend, rebase or force-push; I push.
- Prefer the smallest change that solves the problem. Ask before adding dependencies, changing a schema or a public API.
- If a hook blocks something, don't look for another way; tell me what you need.
