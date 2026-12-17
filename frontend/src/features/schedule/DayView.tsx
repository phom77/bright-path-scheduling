import type { Booking } from "../../api/types";
import { hhmm, longDate, shiftDate } from "../../shared/format";

interface Props {
  date: string; bookings: Booking[]; rooms: string[]; now: string | null;
  onDate: (d: string) => void;
  onMove: (b: Booking) => void; onCancel: (b: Booking) => void; onHistory: (b: Booking) => void;
}

function Card({ b, pair, now, onMove, onCancel, onHistory }: { b: Booking; pair: boolean; now: string | null } &
  Pick<Props, "onMove" | "onCancel" | "onHistory">) {
  const cancelled = b.status === "cancelled";
  const actionable = b.status === "booked" && !b.legacy && (now === null || b.startsAt > now);
  return (
    <div className={`card${cancelled ? " cancelled" : ""}${b.legacy ? " legacy" : ""}${pair ? " pair" : ""}`}>
      <div className="time">{hhmm(b.startsAt)}–{hhmm(b.endsAt)}</div>
      <div>{b.studentName}</div>
      <div className="muted">Tutor {b.tutorId} · {b.id}</div>
      {b.note && <div className="note">{b.note}</div>}
      <div>
        {cancelled && <span className="badge grey">cancelled</span>}
        {b.status === "no_show" && <span className="badge grey">no-show</span>}
        {b.legacy && <span className="badge grey">history</span>}
        {pair && <span className="badge blue">exam pair</span>}
      </div>
      {actionable && (
        <div className="actions">
          <button onClick={() => onMove(b)}>Move</button>
          <button onClick={() => onCancel(b)}>Cancel</button>
          <button onClick={() => onHistory(b)}>History</button>
        </div>
      )}
    </div>
  );
}

export function DayView({ date, bookings, rooms, now, onDate, ...actions }: Props) {
  const lessonCount = new Map<string, number>();
  for (const b of bookings) lessonCount.set(b.lessonId, (lessonCount.get(b.lessonId) ?? 0) + 1);

  return (
    <section className="panel">
      <div className="row">
        <button onClick={() => onDate(shiftDate(date, -1))} aria-label="Previous day">‹</button>
        <input type="date" value={date} onChange={(e) => e.target.value && onDate(e.target.value)} />
        <button onClick={() => onDate(shiftDate(date, 1))} aria-label="Next day">›</button>
        <h2>{longDate(date)}</h2>
        <span className="muted">{bookings.length} bookings</span>
      </div>
      <div className="rooms">
        {rooms.map((room) => {
          const list = bookings.filter((b) => b.roomId === room).sort((a, b) => a.startsAt.localeCompare(b.startsAt));
          return (
            <div key={room} className="room">
              <h3>{room}</h3>
              {list.length === 0 && <p className="muted">—</p>}
              {list.map((b) => (
                <Card key={b.id} b={b} pair={(lessonCount.get(b.lessonId) ?? 0) > 1} now={now} {...actions} />
              ))}
            </div>
          );
        })}
      </div>
    </section>
  );
}
