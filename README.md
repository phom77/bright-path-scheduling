# Bright Path scheduling

Internal tool for a tutoring centre's front desk: book, move and cancel lessons through one path that refuses double bookings, and keep every change visible instead of overwriting it.

- Why it looks like this: [DECISIONS.md](DECISIONS.md)
- The business and its rules: [docs/domain.md](docs/domain.md)

## Run it
Needs Docker only (no local .NET).
```sh
make setup   # git hooks + dependencies
make check   # lint + tests (against a throwaway Postgres)
make run     # db + api on http://localhost:8080
make down    # stop everything
```

## Docs
- `docs/plans/`: what was planned and why, one file per feature
- `docs/ai-workflow.md`: how AI was used in this repo, and its guard rails
