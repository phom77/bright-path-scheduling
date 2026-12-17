# Domain: Bright Path Learning Centre

What a developer needs to know about the business before touching the code. Open questions and the readings chosen for them live in [DECISIONS.md](../DECISIONS.md).

## The centre
- A tutoring centre in Da Nang: 12 tutors, a little under 200 families, 6 rooms above a bakery.
- Lessons are one-to-one, 60 or 90 minutes long.
- Today everything runs on one shared spreadsheet plus WhatsApp groups. Mai, the receptionist, opens the sheet at 07:00, works out who teaches whom, and messages each tutor their day. When a family cancels, she edits the sheet, messages the tutor, and tries to remember to tell the tutor's next family that a slot has opened.
- Mai is the only person who fully understands the sheet, and she goes on leave in eight weeks.
- The owner wants an internal tool, with no budget for a long build: the smallest thing that removes the daily pain.

## Who needs what
| Who | What they told us | What they need |
|---|---|---|
| Owner | "Twice last term we had a student booked into two places at once. The family turned up and nobody knew. That can never happen again — if the system allows it, the system is broken." | Double bookings made impossible. |
| Owner | "I want to open the laptop and see today. Not scroll. See it." | Today's schedule at a glance. |
| Receptionist | Cancellations are the worst part: a family messages at night, she fixes the sheet in the morning, and by then the tutor has already left home. | Cancellations reflected immediately. |
| Receptionist | In exam season she puts two students with one tutor in the same room and slot on purpose, at half price. Families like it; she does it most weeks. | (A practice the rules don't describe. See DECISIONS.md.) |
| Tutor | Gets the day in a message, then a correction, sometimes a third, and doesn't always know which one is real. Has driven in twice for a lesson called off the night before. | One schedule they can trust, with changes clearly marked. |

## Operating rules
Rule IDs are referenced from DECISIONS.md, code and tests.

| ID | Rule |
|---|---|
| R-OPEN | Lessons run Tuesday to Sunday. Closed on Monday, when the rooms are cleaned. Lessons run from mid-morning to mid-evening. |
| R-LOAD | No tutor may be given more than 6 bookings in a single day. It has been broken under pressure; the owner wants it enforced. |
| R-CANCEL | A family may cancel free of charge up to 4 hours before the start. Inside that window the lesson is charged in full and the tutor is still paid. Cancelling frees the room and the slot. A no-show (student just doesn't arrive) frees neither. |
| R-CUTOFF | Tomorrow's schedule is final at 16:00 today. Changes after the cut-off still happen, but must be visible as changes, never quietly overwriting what the tutor was already told. |
| R-ROOM | Six rooms. A room holds one lesson at a time, whoever teaches in it. A tutor can be in only one room at a time. |
| R-STUDENT | A student can be in only one lesson at a time. The owner's absolute rule: "if the system allows it, the system is broken." (From the owner, not the brief's rules table.) |

## Seed data
`data/seed/` holds an export of the real spreadsheet (one week, March 2026), anonymised and tidied so that it loads cleanly. It records what the centre actually ran, which does not always follow the rules above. See `data/seed/README.txt` for the format.
