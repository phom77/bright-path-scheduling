# Decisions: Bright Path scheduling tool

Rule IDs (R-…) refer to [docs/domain.md](docs/domain.md).

Time box: 2.5 h, started 2026-12-17 23:00 (+07).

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
- The owner still has no "today" screen.
- No fees are calculated; a cancellation records who cancelled and when, which is what fees will need.
- Nobody is told when a slot opens.
- No login: a change records who made it as a name, not an account.
