# Guarded booking changes

Status: Approved · Date: 2026-12-18

## Problem
Bookings are typed into a shared sheet that accepts anything and overwrites without a trace. A student was booked into two places at once and nobody knew; tutors can't tell which version of their day is real. The front desk needs one path to book, move and cancel that refuses double bookings and keeps every change. Background: `DECISIONS.md` (phase 3) and `docs/domain.md`.

## Scope
- In: database schema with the hard rules; loading the export with a report; `POST /bookings`, `POST /bookings/{id}/move`, `POST /bookings/{id}/cancel`, `GET /bookings?date=`, `GET /bookings/{id}/changes`, `GET /students`.
- Out (explicitly): React/UI, login, no-show marking, fees, notifications, adding students, changing a booking's tutor, resolving `import_issue` rows through the API.

## Decisions
- Students are referenced by `studentId`, never by typed name — because a typo would create a second student and slip past the no-double-booking constraint; rejected free-text names.
- `move` changes start, room and/or duration, not the tutor — because a new tutor is a cancellation for the old one; rejected tutor changes in `move`.
- A move always creates a new lesson and repoints the booking; the old lesson is cancelled if no active booking is left — because updating a shared lesson in place would also rewrite the times of its other (possibly cancelled) bookings.
- Schema and seed load automatically at API start when the database is empty; `make seed` resets and reloads, printing the report — because `docker compose up` must show data with no extra step.
- New booking ids continue the export's numbering (`L035`, …) — because staff already know that format.
- Every rule break returns `409 {rule, message, conflictsWith}`; malformed input returns `400` — so a client can show the rule to the user.
- Times: "now" from config `Clock:Now` (pinned `2026-03-05T17:00:00+07:00`, injected, fail fast if missing); local time is a fixed +07:00 (Vietnam has no DST) — rejected `DateTime.Now` and tz database lookups.

## Design

### Schema (`backend/src/BrightPath.Api/Database/schema.sql`, embedded resource)
- `CREATE EXTENSION btree_gist`.
- `tutor(id text pk, name, subject)`, `room(id text pk)` with R1–R6 inserted by the schema, `student(id bigint identity pk, name text unique)`.
- `lesson(id bigint identity pk, tutor_id fk, room_id fk, starts_at timestamptz, ends_at timestamptz, status 'scheduled'|'cancelled', legacy bool default false)`
  - `CHECK (ends_at - starts_at IN ('60 min', '90 min'))`, `UNIQUE (id, starts_at, ends_at)`
  - `lesson_room_no_overlap`: `EXCLUDE USING gist (room_id WITH =, tstzrange(starts_at, ends_at) WITH &&) WHERE (status = 'scheduled' AND NOT legacy)`
  - `lesson_tutor_no_overlap`: same on `tutor_id`.
- `booking(id text pk default 'L' || lpad(nextval('booking_number')::text, 3, '0'), lesson_id, starts_at, ends_at, student_id fk, status 'booked'|'cancelled'|'no_show', cancelled_at, cancelled_by 'family'|'centre' null, late_cancellation bool null, note, legacy bool)`
  - `FOREIGN KEY (lesson_id, starts_at, ends_at) REFERENCES lesson (id, starts_at, ends_at) ON UPDATE CASCADE`
  - `UNIQUE (lesson_id, student_id)`; `CHECK ((status = 'cancelled') = (cancelled_at IS NOT NULL))`; non-legacy cancelled rows must have `cancelled_by`.
  - `booking_student_no_overlap`: `EXCLUDE USING gist (student_id WITH =, tstzrange(starts_at, ends_at) WITH &&) WHERE (status <> 'cancelled' AND NOT legacy)` (a no-show still holds the slot).
- `booking_change(id identity pk, booking_id fk, kind 'booked'|'moved'|'cancelled', changed_at, actor text not empty, reason, before jsonb null, after jsonb, after_cutoff bool)`; a trigger raises on `UPDATE` or `DELETE`.
- `import_issue(id identity pk, row_id text, rule text, detail text, loaded bool)`.

### Rules in code (rule ids are returned in `409`s)
| Rule | Check |
|---|---|
| R-PAST | The lesson being changed, and any new start, must be after now. |
| R-OPEN | Local day Tue–Sun; local start ≥ 09:00 and end ≤ 21:00. |
| R-LOAD | Creating a lesson: lock the tutor row (`SELECT … FOR UPDATE`), count the tutor's scheduled lessons that local day; refuse if already 6. Counts lessons, not students. |
| R-PAIR | Joining an existing lesson (same tutor, room, start, end): at most 2 active bookings. |
| R-ROOM / R-STUDENT | From the exclusion constraints (SQLSTATE `23P01`), mapped by constraint name; `conflictsWith` lists the clashing booking ids. |

- Cut-off: a change is `after_cutoff` if now ≥ 16:00 local on the day before the lesson, checked for the old and the new date.
- Late cancellation: `cancelled_by = family` and lesson start − now < 4 h.
- Each write runs in one transaction: rule checks, rows, and the `booking_change` row.

### Seed (`SeedLoader`)
- Reads `data/seed/` (`Seed:Path`; the compose `api` service mounts it read-only; tests use `/src/data/seed`).
- Past = lesson ends at or before now → `legacy = true`. Rows with the same tutor, room, start and end form one lesson; a lesson is `cancelled` when all its bookings are.
- Checks every row: overlaps (room, tutor, student), R-LOAD per tutor-day, R-OPEN.
  - Past: load, record the issue with `loaded = true`.
  - Future overlap: load neither side; every row in the clash goes to `import_issue` with `loaded = false`.
  - Future R-LOAD / R-OPEN: load, record a warning.
- Sets `booking_number` so the next id is one past the highest imported.
- Prints: rows in = loaded + queued, then one line per issue.

### Expected seed report for this export (pinned now Thu 5 Mar 17:00)
- 34 rows in, 32 loaded, 2 queued (L033, L034: T1 in two rooms).
- History: L007/L008 student overlap (R-STUDENT).
- Warnings: T1 on 6 Mar has 7 lessons (R-LOAD, flagged on L027); L027 ends 21:30 (R-OPEN); L032 is on a Monday (R-OPEN).
- L009/L010 share one lesson.

## Acceptance criteria
1. Given two scheduled, non-legacy lessons in the same room with overlapping times, when the second is inserted, then the database rejects it (same for one tutor, and for one student across lessons).
2. Given a cancelled lesson, when a lesson is inserted in the same room and time, then it succeeds.
3. Given any `booking_change` row, when it is updated or deleted, then the database raises.
4. Given the export, when it is loaded, then the counts and issues match "Expected seed report" above, and the next new booking id is `L035`.
5. Given T1 already has 6+ lessons on Fri 6 Mar, when another T1 lesson is booked that day, then `409 R-LOAD`.
6. Given Le Minh Chau has a lesson at a time, when she is booked elsewhere at an overlapping time, then `409 R-STUDENT` with the clashing booking id, and nothing is written.
7. Given an exam pair slot with one student, when a second student books the same tutor, room and time, then they join the same lesson; a third gets `409 R-PAIR`.
8. Given a booking for Fri 6 Mar, when it is created or changed at the pinned now, then its change row has `after_cutoff = true`; for Sat 7 Mar, `false`.
9. Given a family cancels a lesson starting less than 4 h after now, then `late_cancellation = true`; for `centre`, `false`; the room is free afterwards.
10. Given a move, then the change row keeps the old and the new time and room, the old slot is free, and a move into a clash returns `409` and changes nothing.
11. `make check` passes; `docker compose up` serves the seeded data; `make seed` prints the report.

## Tasks (one commit each)
- [x] T1 — `feat(db)`: schema with constraints and append-only trigger; `DatabaseInitializer` (apply, reset); test fixture that resets the database; tests for criteria 1–3. Turn off xUnit parallelization (shared database). Add R-STUDENT (owner's rule) to `docs/domain.md`. (files: `backend/src/BrightPath.Api/Database/*`, `backend/tests/**`, `docs/domain.md`)
- [x] T2 — `feat(seed)`: `SeedLoader` with the report; automatic seed at startup when empty; `seed` command-line mode; `make seed`; compose mount. Tests for criterion 4. (after T1; files: `backend/src/BrightPath.Api/Seed/*`, `Program.cs`, `docker-compose.yml`, `Makefile`, tests)
- [x] T3 — `feat(api)`: clock; `POST /bookings`, `GET /bookings?date=`, `GET /students`; rule checks and `409` mapping. Tests for criteria 5–8. (after T2; files: `backend/src/BrightPath.Api/Bookings/*`, `Program.cs`, tests)
- [x] T4 — `feat(api)`: `move`, `cancel`, `GET /bookings/{id}/changes`. Tests for criteria 9–10. (after T3; files: `backend/src/BrightPath.Api/Bookings/*`, tests)

## Risks / open questions
- A legacy lesson still running at the pinned now would be exempt from the constraints; avoided by defining "past" as ended by now (none of the export's lessons spans 17:00 on 5 Mar).
- R-LOAD relies on the tutor row lock; a lesson inserted outside the API (e.g. raw SQL) bypasses it. Accepted: only the API writes.
- Owner questions Q1–Q3 in DECISIONS.md may change R-PAIR, the R-LOAD count and the cut-off definition.
