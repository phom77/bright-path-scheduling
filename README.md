# Bright Path scheduling

Internal tool for a tutoring centre's front desk: book, move and cancel lessons through one path that refuses double bookings, and keep every change visible instead of overwriting it.

- Why it looks like this: [DECISIONS.md](DECISIONS.md)
- The business and its rules: [docs/domain.md](docs/domain.md)

## Run it
Needs Docker only (no local .NET or Node).
```sh
make setup   # git hooks + dependencies
make run     # db + api + front-desk page on http://localhost:8080
make check   # lint + typecheck + tests (against a throwaway Postgres)
make seed    # reset the database, reload the export, print the report
make down    # stop everything
```

**"Now" is pinned to Thursday 2026-03-05 17:00 (+07:00)**, inside the export's week and just after Friday's 16:00 cut-off. It comes from `Clock__Now`; the real clock is never read. So Friday 6 March onward is bookable, and any change to Friday is a change after the tutor was told.

## What the seed showed
On first start (or `make seed`) the export is checked against the rules and loaded. This is the report:
```
34 rows in = 32 loaded + 2 queued for a decision
L007  R-STUDENT  loaded      Le Minh Chau is in two lessons at 2026-03-04 09:00 (L007, L008)
L008  R-STUDENT  loaded      Le Minh Chau is in two lessons at 2026-03-04 09:00 (L007, L008)
L027  R-LOAD     loaded      T1 has 7 lessons on 2026-03-06 (max 6)
L027  R-OPEN     loaded      Lesson 20:30-21:30 is outside opening hours 09:00-21:00
L032  R-OPEN     loaded      The centre is closed on Mondays (2026-03-09)
L033  R-ROOM     not loaded  T1 is in R1 and R2 at 2026-03-10 09:00 (L033, L034)
L034  R-ROOM     not loaded  T1 is in R1 and R2 at 2026-03-10 09:00 (L033, L034)
```
- **Past rows load as history**, even when they break the rules (L007/L008: the owner's banned double booking happened again this week).
- **Future clashes are not loaded**: L033/L034 wait for a person to choose, instead of whichever row loads first winning.
- **Future rows that break a counted rule load with a warning**: a lesson already promised to a family doesn't vanish because of an import.

## Try it (2 minutes)
Open http://localhost:8080, or use the API directly:
```sh
# Le Minh Chau already has L019 on Fri 09:00. Booking her elsewhere at 09:00 is refused:
curl -s -X POST localhost:8080/bookings -H 'Content-Type: application/json' \
  -d '{"studentId":1,"tutorId":"T3","roomId":"R4","startsAt":"2026-03-06T09:00:00+07:00","durationMin":60,"actor":"Mai"}'
# → 409 {"rule":"R-STUDENT","message":"The student already has a lesson at that time.","conflictsWith":["L019"]}

# T1 already has 7 lessons on Friday:
curl -s -X POST localhost:8080/bookings -H 'Content-Type: application/json' \
  -d '{"studentId":1,"tutorId":"T1","roomId":"R4","startsAt":"2026-03-06T15:00:00+07:00","durationMin":60,"actor":"Mai"}'
# → 409 {"rule":"R-LOAD",...}

# Book Saturday, then move it to Friday: the move is recorded, flagged after the cut-off.
curl -s -X POST localhost:8080/bookings -H 'Content-Type: application/json' \
  -d '{"studentId":1,"tutorId":"T2","roomId":"R4","startsAt":"2026-03-07T13:00:00+07:00","durationMin":60,"actor":"Mai"}'
curl -s -X POST localhost:8080/bookings/<id>/move -H 'Content-Type: application/json' \
  -d '{"startsAt":"2026-03-06T16:00:00+07:00","actor":"Mai","reason":"family asked"}'
curl -s localhost:8080/bookings/<id>/changes   # booked → moved, before/after kept, afterCutoff: true
```
`studentId` 1 is Le Minh Chau on a fresh seed (`GET /students`).

## API
| Endpoint | Does |
|---|---|
| `POST /bookings` | Book; joins an existing lesson with the same tutor, room and time as an exam pair (max 2). |
| `POST /bookings/{id}/move` | New start, room and/or duration; the tutor never changes. |
| `POST /bookings/{id}/cancel` | `cancelledBy`: `family` or `centre`; records whether it was late. |
| `GET /bookings?date=YYYY-MM-DD` | A day's bookings, including cancelled and history. |
| `GET /bookings/{id}/changes` | Every change to a booking, oldest first. |
| `GET /students`, `/tutors`, `/rooms`, `/import-issues`, `/now` | Reference data, the seed's issues, the pinned clock. |

A refusal is `409 {"rule", "message", "conflictsWith"}`; the rule ids are in [docs/domain.md](docs/domain.md).

## Layout
Clean Architecture, dependencies point inward: Api → Application → Domain; Infrastructure → Application.
- `backend/src/BrightPath.Domain/`: pure rules (R-OPEN, R-CUTOFF, R-CANCEL, limits) and rule ids; no dependencies
- `backend/src/BrightPath.Application/`: use cases (book, move, cancel, seed import) and the ports they need
- `backend/src/BrightPath.Infrastructure/`: Postgres (Dapper, `Persistence/schema.sql`), the pinned clock, the CSV reader
- `backend/src/BrightPath.Api/`: composition root and HTTP endpoints; serves the front-desk page
- `backend/tests/`: domain unit tests and API/database tests against a real Postgres
- `frontend/src/`: `api/` (typed client), `features/` (schedule, booking, history, import issues), `shared/`
- `docs/schema.md`: the database schema as a diagram, with what each constraint enforces
- `docs/plans/`: what was planned and why · `docs/ai-workflow.md`: how AI was used, and its guard rails
