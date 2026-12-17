import { useState } from "react";
import { cancelBooking } from "../../api/endpoints";
import type { Booking, BookingResult } from "../../api/types";
import { Dialog } from "../../shared/Dialog";
import { ErrorBox } from "./RefusalBox";

interface Props { booking: Booking; onClose: () => void; onChanged: () => void }

export function CancelDialog({ booking, onClose, onChanged }: Props) {
  const [cancelledBy, setBy] = useState<"family" | "centre">("family");
  const [reason, setReason] = useState("");
  const [actor, setActor] = useState("Mai");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<BookingResult | null>(null);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      setDone(await cancelBooking(booking.id, { cancelledBy, actor, reason: reason || undefined }));
      onChanged();
    } catch (err) {
      setError(err);
    }
  }

  return (
    <Dialog title={`Cancel ${booking.id} · ${booking.studentName}`} onClose={onClose}>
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
    </Dialog>
  );
}
