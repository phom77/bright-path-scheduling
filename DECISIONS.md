# Decisions: Bright Path scheduling tool

Time box: 2.5 h, started 2026-12-17 23:00 (+07).

## 1. Reading the situation

### What actually hurts
- **Double bookings.** The owner's only absolute rule: "a student booked into two places at once ... the family turned up and nobody knew. That can never happen again." The export still contains one (L007/L008).
- **Changes don't reliably reach tutors.** Evening cancellations are fixed the next morning; tutors get a message, a correction, a third message, and can't tell which is real. One drove in twice for a lesson already called off.
- **One person holds the system.** Only Mai fully understands the sheet, and she leaves in eight weeks. The rules must live in the tool, not in her head.
- **The owner can't see today at a glance.**

Mentioned, but not where the pain is: telling the next family that a slot opened up; charging late cancellations.

### Questions for the owner first
| # | Question | How the answer changes what I build |
|---|---|---|
| 1 | Do you know about and approve "exam pairs" (two students, one tutor, one room, one slot, half price)? Up to how many students? | Yes: a lesson holds 1–2 students and "one lesson per room" still holds. No: the system blocks it, and we should talk first, because families like it and Mai does it most weeks. |
| 2 | Is 6 bookings per tutor per day a hard stop, or may someone override it with a reason? | Hard stop: rejected, no override path. Override: needs a recorded reason and who approved it. |
| 3 | After Mai leaves, who adds, moves and cancels lessons? | One person: no login, but every change still records who made it. Several people: simple user accounts. |
| 4 | Will tutors open a link to see their day, or does it have to stay WhatsApp? | Link: a per-tutor view replaces the morning messages. WhatsApp: the tool produces the message, including "what changed since you were told". |
| 5 | When the centre cancels (e.g. tutor sick), is the family charged and the tutor paid? Is a no-show charged? | Decides whether a cancellation must record who cancelled, and which fee rule applies to each case. |
| 6 | What are the real opening hours? The export has lessons from 09:00 to 21:30. | Sets the validation window for new bookings. |
| 7 | What should happen to past rows that break the rules? | Default: keep them as history and report them. Anything still upcoming needs a person to decide. |

### Where the brief doesn't hold together, and the reading I chose
- **"One-to-one" and "a room holds one lesson" vs exam pairs.** Mai puts two students with one tutor in one room on purpose, most weeks. Reading: an exam pair is *one lesson with two students*, not two clashing lessons. The owner's ban is one student in two places, the opposite case. Pending Q1.
- **The cut-off vs how the day is actually built.** "Tomorrow is final at 16:00 today", yet Mai works out the day at 07:00 and messages tutors then. Reading: 16:00 is the process the owner wants; after it, changes must show up as changes.
- **Late cancellation is written for families.** L017 was cancelled by the centre (tutor sick) 1 h 20 before the start. Applied literally, the family pays for our tutor being ill. Reading: the fee rule applies only when the family cancels.
- **No-show "frees neither"**, but nothing says whether it is charged. Reading: a no-show keeps the room and tutor slot; charging is out of scope.
- **"Nothing here you need to repair"**, yet rows break the rules. Reading: the format is clean, the content is history. Import as-is, report, never auto-fix.
- **12 tutors, 6 rooms, ~200 families** vs 3 tutors, 3 rooms and 6 students in the export. Reading: the export is a slice; design for the full size.

### What the export shows (every row checked against every rule)
- **L007 / L008**, Wed 4 Mar 09:00: Le Minh Chau booked with T3 and T2 at the same time. L008's note: "added by phone; family confirmed". This is exactly what the owner banned.
- **L033 / L034**, Tue 10 Mar 09:00, the export date: T1 teaching in R1 and R2 at once. Not history but a live clash, so a person has to choose.
- **L009 / L010**: exam pair, T1 in R1. Intended.
- **T1 on Fri 6 Mar**: 7 bookings (limit 6); the 7th, L027, ends at 21:30.
- **L032**, Mon 9 Mar: a closed day. "Moved from Sunday at the family's request", although Sunday had free rooms.
- **L017**: late cancellation by the centre (see above). **L005**: family cancelled 5 h 45 before the start, so free.
- The export has no created or changed timestamps, so it cannot show which bookings changed after a tutor was told.

### Principles
1. **History is fact.** It is what tutors were paid for and families were charged for. Import it as-is and report what breaks the rules.
2. **Rules apply to every new booking and every change.**
3. **Only a person resolves a conflict.** The tool flags it; it never guesses which lesson is the real one.

### Assumptions I had to invent
- All times are local Asia/Ho_Chi_Minh (+07:00, as in `cancelled_at`).
- Opening hours are 09:00–21:00, Tuesday to Sunday, until the owner answers Q6.
- Lessons are 60 or 90 minutes; an exam pair has at most 2 students.
- Rooms R1–R6 exist even though the export only uses R1–R3.
