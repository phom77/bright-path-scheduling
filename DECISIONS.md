# Decisions: Bright Path scheduling tool

Rule IDs (R-…) refer to [docs/domain.md](docs/domain.md).

Time box: 2.5 h, started 2026-12-17 23:00 (+07), finished 2026-12-18 01:11. After the time box, with no behaviour change: the backend was split into Clean Architecture projects, the UI layout was fixed, and a schema diagram was added (`docs/schema.md`).

**Pinned "now": Thursday 2026-03-05 17:00 +07.** Inside the export's week, just after Friday's 16:00 cut-off: any change to Friday is a change after the tutor was told, and Friday is the day T1 already has 6 bookings. The app reads this from config, never from the real clock.

## 1. Reading the situation

### What actually hurts
- **Double bookings.** The owner's only absolute rule: "a student booked into two places at once ... the family turned up and nobody knew. That can never happen again." The owner speaks of "twice last term"; the export shows it happened again this week (L007/L008), and the owner may not know.
- **Changes don't reliably reach tutors.** Evening cancellations are fixed the next morning; tutors get a message, a correction, a third message, and can't tell which is real. One drove in twice for a lesson already called off.
- **One person holds the system.** Only Mai fully understands the sheet, and she leaves in eight weeks. The rules must live in the tool, not in her head.
- **The owner can't see today at a glance.**

Mentioned, but not where the pain is: telling the next family that a slot opened up; charging late cancellations.

### Questions for the owner first
| # | Question | How the answer changes what I build |
|---|---|---|
| 1 | Do you know about and approve "exam pairs" (two students, one tutor, one room, one slot, half price)? Up to how many students? Does a pair count as 1 or 2 of a tutor's 6 daily bookings? | Yes: a lesson holds 1–2 students and "one lesson per room" still holds; the count decides how R-LOAD is computed. No: the system blocks it, and we should talk first, because families like it and Mai does it most weeks. |
| 2 | Is 6 bookings per tutor per day a hard stop, or may someone override it with a reason? | Hard stop: rejected, no override path. Override: needs a recorded reason and who approved it. |
| 3 | When is a tutor "told" their day: at the 16:00 cut-off, or when Mai sends the message? | Cut-off: "changed after the tutor was told" is computed from the lesson date. Message: the tool must record when each tutor was sent their schedule. |
| 4 | Will tutors open a link to see their day, or does it have to stay WhatsApp? | Link: a per-tutor view replaces the morning messages. WhatsApp: the tool produces the message, including "what changed since you were told". |
| 5 | When the centre cancels (e.g. tutor sick), is the family charged and the tutor paid? Is a no-show charged? | Decides whether a cancellation must record who cancelled, and which fee rule applies to each case. |

### Where the brief doesn't hold together, and the reading I chose
- **"One-to-one" and "a room holds one lesson" vs exam pairs.** Mai puts two students with one tutor in one room on purpose, most weeks. Reading: an exam pair is *one lesson with two students*, not two clashing lessons. The owner's ban is one student in two places, the opposite case. Pending Q1. (R-ROOM)
- **The cut-off (R-CUTOFF) vs how the day is actually built.** "Tomorrow is final at 16:00 today", yet Mai works out the day at 07:00 and messages tutors then. Reading: 16:00 is the process the owner wants; after it, changes must show up as changes.
- **Late cancellation (R-CANCEL) is written for families.** L017 was cancelled by the centre (tutor sick) 1 h 20 before the start. Applied literally, the family pays for our tutor being ill. Reading: the fee rule applies only when the family cancels.
- **No-show "frees neither"**, but nothing says whether it is charged. Reading: a no-show keeps the room and tutor slot; charging is out of scope.
- **Exam pairs vs the 6-bookings limit (R-LOAD).** A pair is one lesson but two bookings. Reading: R-LOAD counts lessons (the tutor's time), not students. Pending Q1.

### What the export shows (every row checked against every rule)
- **L007 / L008**, Wed 4 Mar 09:00: Le Minh Chau booked with T3 and T2 at the same time. L008's note: "added by phone; family confirmed". This is exactly what the owner banned.
- **L033 / L034**, Tue 10 Mar 09:00, the export date: T1 teaching in R1 and R2 at once. Still upcoming at the pinned now, so a person has to choose. It may also be an exam pair keyed into the wrong room; the tool can't tell, which is why it only flags.
- **L009 / L010**: exam pair, T1 in R1. Intended.
- **T1 on Fri 6 Mar**: 7 bookings (limit 6); the 7th, L027, ends at 21:30.
- **L032**, Mon 9 Mar: a closed day. "Moved from Sunday at the family's request", and no Sunday row is left: the move overwrote the original. This is the overwrite R-CUTOFF forbids, visible in the data.
- **L017**: late cancellation by the centre (see above). **L005**: family cancelled 5 h 45 before the start, so free.
- **L021 / L022**, Fri 6 Mar: Tran Bao Long with T1 at 11:30 and again at 13:00. Possibly a move that left the old row behind; if so T1's 7th booking is really 6. A question for Mai, not something to assume.
- The export has no created or changed timestamps, so it cannot show which bookings changed after a tutor was told.

### Principles
1. **History is fact.** It is what tutors were paid for and families were charged for. Import it as-is and report what breaks the rules. Each export row becomes one booking under its own L-id; rows with the same tutor, room and start (L009/L010) share one lesson.
2. **Rules apply to every new booking and every change.**
3. **Only a person resolves a conflict.** The tool flags it; it never guesses which lesson is the real one.

### Assumptions I had to invent
- All times are local Asia/Ho_Chi_Minh (+07:00, as in `cancelled_at`).
- Opening hours are 09:00–21:00, Tuesday to Sunday (R-OPEN says only "mid-morning to mid-evening"; the export runs 09:00–21:30).
- Past rows that break the rules are kept as history and reported; anything still upcoming is left for a person to decide.
- An exam pair has at most 2 students.
- The export is a slice: 3 of 12 tutors, 3 of 6 rooms, 6 students. Rooms R1–R6 exist; the design is for the full size.
- "Nothing here you need to repair" (export README) means the format, not the content.

## 2. Choosing what to build

### Features this tool needs
1. **Guarded booking changes**: book, move and cancel lessons through one path that refuses double bookings and rule breaks, and records every change instead of overwriting.
2. **Tutor's day**: one schedule per tutor they can trust, with changes after the cut-off marked as changes.
3. **Today board**: the owner opens the laptop and sees today by room and hour.
4. **Cancellation fees**: who cancelled, how late, and whether the family is charged and the tutor paid.
5. **Open-slot notice**: tell a waiting family when a cancellation frees a slot.
6. **Rule-violation report**: list existing bookings that break the rules, starting with upcoming ones (L033/L034).

### The one I build: 1, guarded booking changes
- **It is the owner's only absolute rule.** "If the system allows it, the system is broken" is about writes. Every other feature reads data that this one keeps correct.
- **It fixes the shared root cause.** The strongest alternative is the tutor's day (2): the receptionist calls cancellations "the worst part", and it hurts daily. But double bookings and confused tutors fail for the same reason: the sheet accepts any edit and overwrites without a trace (L032 lost its Sunday row; L007/L008 went in unchecked). Fix the write path and keep every change, and the tutor's day becomes a read of that record.
- **It moves the rules out of Mai's head.** After she leaves, whoever takes over cannot break R-ROOM, R-LOAD or R-OPEN by accident.
- 6 does not come for free: if the database refuses clashes, the export's clashes won't load as they are. How history is loaded is a Phase 3 decision.

### What I leave broken
- Tutors are still told by WhatsApp. Changes are recorded, but nothing delivers them, so pain 2 is only half solved.
- The owner still has no "today" board. The front desk gets a page for this feature only (see "Front-desk page" below): a day view to pick what to change, not an overview.
- No fees are calculated; a cancellation records who cancelled and when, which is what fees will need.
- Nobody is told when a slot opens.
- No login: a change records who made it as a name, not an account.

## 3. Design

### Data model (the part this feature needs)
| Table | Holds | Enforced by the database |
|---|---|---|
| `tutor`, `room`, `student` | Reference data. Students are keyed by name, as in the export. | — |
| `lesson` | One tutor in one room for one time range. An exam pair is one lesson. | No two active lessons overlap in a room or for a tutor (R-ROOM): `EXCLUDE USING gist`. Length is 60 or 90 minutes. |
| `booking` | One student in one lesson. Imported rows keep their L-id. Carries the lesson's start and end through a composite foreign key with `ON UPDATE CASCADE`, so they can't drift. | **No student in two places at once**: `EXCLUDE` on student and time, for every booking that isn't cancelled (a no-show still holds the slot). A student appears once per lesson. |
| `booking_change` | Every change: booking, kind (`booked`, `moved`, `cancelled`), when, who, state before and after, reason, and whether it happened after the cut-off. | Append-only: a trigger rejects `UPDATE` and `DELETE`. |
| `import_issue` | Export rows that break a rule: row, rule, detail, and whether it was loaded. | — |

The overlap constraints skip rows flagged `legacy` (see below) and cancelled ones: cancelling frees the room and the slot (R-CANCEL).

### Representing a booking cancelled or moved after the tutor was told
- Nothing is overwritten silently. The `booking` and `lesson` rows hold the current state; each change also writes a `booking_change` row with before and after, in the same transaction.
- A cancelled booking stays, with status `cancelled`, `cancelled_at`, who cancelled (`family` or `centre`), and whether it was late (R-CANCEL). If it was the lesson's last student, the lesson is cancelled too, which frees the room.
- A move changes the lesson's time or room (or moves the student to a new lesson, if they were half of a pair). The change row keeps the old time and room.
- "After the tutor was told" means after 16:00 on the day before the lesson (R-CUTOFF; pending Q3). It is checked for both the old and the new date and stored on the change row, so a tutor's day can later show exactly what changed since they were told.

### Loading the export
Standard data migration: check every row against the rules, load what is sound, queue the rest for a person, report the counts. Never fix a row, and never loosen the live constraints for old data. The pinned now splits the rows.

| Rows | Treatment | In the export |
|---|---|---|
| Past (before now) | Loaded as-is, flagged `legacy`, so the overlap constraints skip them. Violations are reported. They happened: tutors were paid, families charged. | L007/L008, L009/L010, L017 |
| Future, clashing (room, tutor or student) | **Not loaded.** Every row in the clash goes to `import_issue`. Loading whichever comes first would be the tool guessing. | L033/L034 |
| Future, breaking a rule checked in code (R-LOAD, R-OPEN) | Loaded, with a warning. A lesson promised to a family must not vanish because of an import. | L027 (T1's 7th on Fri, ends 21:30), L032 (Monday) |
| Future, clean | Loaded normally; every constraint applies to them. | the rest |

The seed prints the report: rows in = loaded + queued, then each issue with its rule.

### Which rules live where
- **Database: what must never be possible, whatever code runs.** Room, tutor and student overlaps, lesson length, a student once per lesson, the append-only change log. Concurrent requests can't slip past an exclusion constraint.
- **Code: what needs the clock, the calendar or a count.**
  - R-LOAD: at most 6 lessons per tutor per local day. It counts lessons, not students (pending Q1). It locks the tutor's row while checking, so two requests can't both take the 6th place.
  - R-OPEN: Tuesday to Sunday, 09:00–21:00.
  - At most 2 students in a lesson.
  - No changes to lessons that have already started.
  - R-CUTOFF and R-CANCEL are recorded, not refused: changes after the cut-off still happen, they just have to show.
- A constraint can't read "now", and these rules give clearer errors and simpler tests in code.

### Time
"Now" comes from config (`Clock__Now=2026-03-05T17:00:00+07:00`), injected as a clock, never `DateTime.Now`. Times are stored as `timestamptz`; "a day" means a local day in Asia/Ho_Chi_Minh.

### API
| Endpoint | Does |
|---|---|
| `POST /bookings` | Book a student with a tutor, a room and a start. Joins an existing lesson with the same tutor, room and time if it has room for a second student (an exam pair); otherwise creates a lesson. |
| `POST /bookings/{id}/move` | New start and/or room. |
| `POST /bookings/{id}/cancel` | Who cancelled (`family` or `centre`) and why. |
| `GET /bookings?date=YYYY-MM-DD` | The day's bookings, to check the result. |
| `GET /bookings/{id}/changes` | The booking's change history. |

Every write carries `actor` (a name; there is no login). A rule break returns `409` with the rule and what it clashes with, e.g. `{"rule": "R-ROOM", "conflictsWith": ["L024"]}`.

**Rejected endpoint: `PATCH /bookings/{id}`.** A generic edit hides intent. Moving and cancelling follow different rules and must show as different changes; a patch that changes the time and the status at once can't be recorded honestly. `DELETE` is rejected for the same reason: deleting erases what the tutor was told.

**Rejected suggestion: event sourcing.** Full audit sounds like an event store, but the owner's rule is about overlaps across rooms, tutors and students. In a table, Postgres enforces that atomically; with events, the check moves into code and must handle concurrency by hand. The append-only change log gives the audit trail this centre needs.

### Front-desk page
A JSON API proves the rules to a developer, not to the owner or Mai. So the feature gets one page, served by the API (React + Vite, built into the same image): a day view by room, a booking form, move and cancel, a booking's history, and the seed's "needs a decision" list. A refusal shows the rule in plain words and the booking it clashes with. It adds no capability the API doesn't have.

## 4. Reflection

### With another week
1. **The tutor's day.** A per-tutor link showing their schedule and "changed since you were told", read straight from `booking_change`. This finishes the receptionist's "worst part", which today is only half solved.
2. **Resolving queued rows.** Let a person choose between L033 and L034 in the page, recorded like any other change.
3. **The owner's answers.** Q1–Q3 decide R-PAIR, how R-LOAD counts a pair, and what "told" means. Each is a small change because the rule lives in one place.
4. **Who changed it.** Accounts instead of a typed name, before more than one person edits.
5. **Fees.** Cancellations already record who cancelled and whether it was late; billing can read that.

### What I know is weak
- **Booking ids can skip numbers.** A refused booking still consumes a value from the sequence (Postgres sequences are not transactional), so the next good booking may be L036, not L035. Nothing is lost or duplicated; a gap-free counter would serialise every write, which isn't worth it.
- **R-LOAD, R-OPEN and R-PAIR live only in code.** A row inserted with raw SQL skips them. The overlaps can't be skipped; these can.
- **"Told" is assumed to be the 16:00 cut-off** (Q3). Nothing records when a tutor was actually sent their day.
- **Legacy rows are frozen.** They are exempt from the constraints and cannot be corrected through the API.
- **The page has no automated tests**, only type-checking and lint. The rules it shows are tested in the API.
- **Out of scope, still manual:** adding students, changing a booking's tutor, recording a no-show.

### Where the AI assistant helped
I used Claude Code throughout, with roles set up in this repo (`docs/ai-workflow.md`):
- **Reading.** The brief's PDF text layer was scrambled, so the assistant read the rendered pages. It also checked all 34 rows against every rule with a script; that is where L032's missing Sunday row and the L033/L034 live clash came from.
- **Review.** An independent reviewer agent, with a fresh context, critiqued phases 1–2. It caught three real problems: "import as-is" contradicted "an exam pair is one lesson", no date was pinned, and the violation report was not "free" once the database refuses clashes.
- **Code.** An implementer agent wrote each planned task from a brief. Before every commit, the main session read the diff and ran `make check`. For example, it confirmed that a move refused by R-LOAD rolls back the old lesson's cancellation, and that a test proves it.
- **The decisions were mine:** which feature, the exam-pair reading, how history is loaded, the stack, and adding the page.

### A suggestion I threw away
The assistant first proposed flagging **every** imported row as legacy and exempting it from the overlap constraints. It is simple, and the export loads cleanly. I rejected it because the future rows (6–10 March) would then sit in the live schedule unguarded: a new booking could clash with them and the database would let it through. That is exactly "if the system allows it, the system is broken". Splitting on the pinned now keeps the history as it was and still guards every future slot. It cost one table (`import_issue`) and about twenty minutes.

I also turned down two other suggestions:
- **Event sourcing** (see section 3).
- **Dropping the UI.** The assistant suggested it to save time. I kept a page, because the owner should be able to try the rule, not read JSON.

