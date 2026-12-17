import { useEffect, useState } from "react";
import { getChanges } from "../../api/endpoints";
import type { Change, Snapshot } from "../../api/types";
import { hhmm, longDate, dateOf } from "../../shared/format";

const slot = (s: Snapshot) => `${longDate(dateOf(s.startsAt))} ${hhmm(s.startsAt)}–${hhmm(s.endsAt)} ${s.roomId}`;

export function HistoryPanel({ bookingId, onClose }: { bookingId: string; onClose: () => void }) {
  const [changes, setChanges] = useState<Change[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getChanges(bookingId).then(setChanges).catch((e: Error) => setError(e.message));
  }, [bookingId]);

  return (
    <section className="panel">
      <div className="row">
        <h2>History of {bookingId}</h2>
        <button onClick={onClose}>Close</button>
      </div>
      {error && <div className="box refusal">{error}</div>}
      {changes?.length === 0 && <p className="muted">No recorded changes.</p>}
      <ol className="changes">
        {changes?.map((c, i) => (
          <li key={i}>
            <strong className={`kind ${c.kind}`}>{c.kind}</strong>
            <span> {c.changedAt.slice(0, 10)} {hhmm(c.changedAt)} by {c.actor}</span>
            {c.reason && <span className="muted"> · “{c.reason}”</span>}
            {c.afterCutoff && <span className="badge amber">After cut-off</span>}
            <div className="muted">
              {c.before ? `${slot(c.before)} → ` : ""}{slot(c.after)}
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}
