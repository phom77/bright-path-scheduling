# Database schema

Source: [`backend/src/BrightPath.Infrastructure/Persistence/schema.sql`](../backend/src/BrightPath.Infrastructure/Persistence/schema.sql). Rule IDs refer to [domain.md](domain.md).

```mermaid
erDiagram
    TUTOR ||--o{ LESSON : teaches
    ROOM ||--o{ LESSON : hosts
    LESSON ||--|{ BOOKING : "holds 1-2 students"
    STUDENT ||--o{ BOOKING : attends
    BOOKING ||--o{ BOOKING_CHANGE : "every change, append-only"

    TUTOR {
        text id PK "T1"
        text name
        text subject
    }
    ROOM {
        text id PK "R1-R6"
    }
    STUDENT {
        bigint id PK
        text name UK
    }
    LESSON {
        bigint id PK
        text tutor_id FK
        text room_id FK
        timestamptz starts_at
        timestamptz ends_at "60 or 90 min after start"
        text status "scheduled | cancelled"
        boolean legacy "past row from the export"
    }
    BOOKING {
        text id PK "L001... continues the export"
        bigint lesson_id FK "with starts_at, ends_at"
        timestamptz starts_at "copied from lesson via composite FK"
        timestamptz ends_at
        bigint student_id FK
        text status "booked | cancelled | no_show"
        timestamptz cancelled_at
        text cancelled_by "family | centre"
        boolean late_cancellation
        text note
        boolean legacy
    }
    BOOKING_CHANGE {
        bigint id PK
        text booking_id FK
        text kind "booked | moved | cancelled"
        timestamptz changed_at
        text actor
        text reason
        jsonb before
        jsonb after
        boolean after_cutoff
    }
    IMPORT_ISSUE {
        bigint id PK
        text row_id "export row, e.g. L033"
        text rule
        text detail
        boolean loaded
    }
```

## What the database enforces
| Constraint | Table | Rule | Applies to |
|---|---|---|---|
| `lesson_room_no_overlap` (EXCLUDE) | lesson | R-ROOM: one lesson per room at a time | scheduled, non-legacy lessons |
| `lesson_tutor_no_overlap` (EXCLUDE) | lesson | R-ROOM: a tutor in one place at a time | scheduled, non-legacy lessons |
| `booking_student_no_overlap` (EXCLUDE) | booking | R-STUDENT: a student in one lesson at a time | non-cancelled, non-legacy bookings (a no-show still holds the slot) |
| `lesson_duration` (CHECK) | lesson | lessons are 60 or 90 minutes | all |
| `booking_lesson_fk` (FK on id + times) | booking | a booking's times always equal its lesson's | all |
| `booking_lesson_student_key` (UNIQUE) | booking | a student once per lesson | all |
| `booking_cancelled_by_required` (CHECK) | booking | R-CANCEL: new cancellations record who cancelled | non-legacy |
| `booking_change_no_update_delete` (trigger) | booking_change | R-CUTOFF: changes are never rewritten or deleted | all |

Rules that need the clock or a count (R-PAST, R-OPEN, R-LOAD, R-PAIR, the cut-off flag, late cancellation) live in `BrightPath.Domain` and are applied by `BrightPath.Application`. See DECISIONS.md, "Which rules live where".

`import_issue` stands alone: it records export rows that broke a rule, including the ones not loaded (L033/L034), so a person can decide.
