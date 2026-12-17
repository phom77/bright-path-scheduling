import { useState } from "react";
import { api, type Booking, type BookingResult } from "./api";
import { ErrorBox } from "./Refusal";
import { dateOf, hhmm, toIso } from "./format";

interface Props { booking: Booking; rooms: string[]; onClose: () => void; onChanged: () => void }

function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: React.ReactNode }) {
  return (
    <div className="overlay" onClick={onClose}>
      <div className="dialog" role="dialog" aria-label={title} onClick={(e) => e.stopPropagation()}>
        <h2>{title}</h2>
        {children}
      </div>
    </div>
  );
}

const minutes = (b: Booking) => (Date.parse(b.endsAt) - Date.parse(b.startsAt)) / 60000;

export function MoveDialog({ booking, rooms, onClose, onChanged }: Props) {
  const [date, setDate] = useState(dateOf(booking.startsAt));
  const [time, setTime] = useState(hhmm(booking.startsAt));
  const [roomId, setRoomId] = useState(booking.roomId);
  const [durationMin, setDuration] = useState(minutes(booking) === 90 ? 90 : 60);
  const [reason, setReason] = useState("");
  const [actor, setActor] = useState("Mai");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<BookingResult | null>(null);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      setDone(await api.move(booking.id, {
        startsAt: toIso(date, time), roomId, durationMin, actor, reason: reason || undefined,
      }));
      onChanged();
    } catch (err) {
      setError(err);
    }
  }

  return (
    <Modal title={`Move ${booking.id} · ${booking.studentName}`} onClose={onClose}>
      <form onSubmit={submit} className="form">
        <label>New date<input type="date" value={date} onChange={(e) => setDate(e.target.value)} required /></label>
        <label>Time<input type="time" value={time} onChange={(e) => setTime(e.target.value)} required /></label>
        <label>Room
          <select value={roomId} onChange={(e) => setRoomId(e.target.value)}>
            {rooms.map((r) => <option key={r}>{r}</option>)}
          </select>
        </label>
        <label>Duration
          <select value={durationMin} onChange={(e) => setDuration(Number(e.target.value))}>
            <option value={60}>60 min</option>
            <option value={90}>90 min</option>
          </select>
        </label>
        <label>Reason<input value={reason} onChange={(e) => setReason(e.target.value)} /></label>
        <label>Your name<input value={actor} onChange={(e) => setActor(e.target.value)} required /></label>
        <div className="actions">
          <button type="button" onClick={onClose}>Close</button>
          <button type="submit" className="primary" disabled={done != null}>Move</button>
        </div>
      </form>
      {done && (
        <div className="box success">
          Moved. {done.afterCutoff && <span className="badge amber">After cut-off — tell the tutor</span>}
        </div>
      )}
      {error != null && <ErrorBox error={error} />}
    </Modal>
  );
}

export function CancelDialog({ booking, onClose, onChanged }: Omit<Props, "rooms">) {
  const [cancelledBy, setBy] = useState<"family" | "centre">("family");
  const [reason, setReason] = useState("");
  const [actor, setActor] = useState("Mai");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<BookingResult | null>(null);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      setDone(await api.cancel(booking.id, { cancelledBy, actor, reason: reason || undefined }));
      onChanged();
    } catch (err) {
      setError(err);
    }
  }

  return (
    <Modal title={`Cancel ${booking.id} · ${booking.studentName}`} onClose={onClose}>
      <form onSubmit={submit} className="form">
        <label>Cancelled by
          <select value={cancelledBy} onChange={(e) => setBy(e.target.value as "family" | "centre")}>
            <option value="family">Family</option>
            <option value="centre">Centre</option>
          </select>
        </label>
        <label>Reason<input value={reason} onChange={(e) => setReason(e.target.value)} /></label>
        <label>Your name<input value={actor} onChange={(e) => setActor(e.target.value)} required /></label>
        <div className="actions">
          <button type="button" onClick={onClose}>Close</button>
          <button type="submit" className="danger" disabled={done != null}>Cancel booking</button>
        </div>
      </form>
      {done && (
        <div className="box success">
          Cancelled.
          {done.lateCancellation && <span className="badge amber">Late cancellation — charged in full</span>}
        </div>
      )}
      {error != null && <ErrorBox error={error} />}
    </Modal>
  );
}
