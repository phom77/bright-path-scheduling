# Bright Path scheduling

Internal tool for Bright Path Learning Centre's front desk: book, move and cancel lessons without double bookings, keeping every change. Business context: `docs/domain.md`; decisions: `DECISIONS.md`.

## Commands
Everything runs in Docker; there is no local .NET SDK. Use `make`, not `dotnet` directly.
- `make setup`: install git hooks + restore dependencies (run once after cloning)
- `make check`: `dotnet format --verify-no-changes` + `dotnet test` against a throwaway Postgres; must pass before every commit (the pre-commit hook runs it)
- `make run`: `docker compose up` (db + api on http://localhost:8080)
- `make down`: stop everything, including the dev services

## Stack & layout
- C# / .NET 10 minimal API, Dapper + Npgsql, PostgreSQL 17, xUnit; React + Vite + TS; Docker Compose
- Clean Architecture: `BrightPath.Domain` (pure rules) ← `BrightPath.Application` (use cases, ports) ← `BrightPath.Infrastructure` (Postgres, clock, CSV) ← `BrightPath.Api` (composition, endpoints). Never reference outward.
- `backend/tests/BrightPath.Api.Tests/`: tests by layer/feature · `frontend/src/`: `api/`, `features/`, `shared/` · `data/seed/`: the export · `docs/schema.md`: schema diagram · `docs/plans/`: one plan per feature

## Project facts Claude must respect
- "Now" is pinned to 2026-03-05 17:00 +07 via config (`Clock__Now`); never use the real clock (`DateTime.Now`, `NOW()`).
- `data/seed/` is the raw export: never edit it; report rows that break the rules instead of fixing them.
- Rules that must never be broken live in the database (constraints); rules that need the clock or a count live in code. See DECISIONS.md, "Which rules live where".
- Rule IDs (R-ROOM, R-LOAD, R-OPEN, R-CANCEL, R-CUTOFF) come from `docs/domain.md`; cite them in code, errors and test names.
- Code, comments, docs and commit messages in English.

## How we work
- Roles: the main session (Opus) discusses with me, plans, briefs, reviews and commits. The `implementer` subagent (Sonnet) writes one task at a time. The `reviewer` subagent (Opus, fresh context) reviews before I push.
- Flow: `/plan` → I approve → `/build` → `/review` → I push.
- Small changes can skip `/plan`, but still go through tests and `/commit`.
- One logical change per commit; the message says what and why. Never amend, rebase or force-push; I push.
- Prefer the smallest change that solves the problem. Ask before adding dependencies, changing a schema or a public API.
- If a hook blocks something, don't look for another way; tell me what you need.
