import { useCallback, useEffect, useState } from "react";
import { getBookings, getImportIssues, getNow, getRooms, getStudents, getTutors } from "./api/endpoints";
import type { Booking, ImportIssue, Student, Tutor } from "./api/types";
import { BookingForm } from "./features/booking/BookingForm";
import { CancelDialog } from "./features/booking/CancelDialog";
import { MoveDialog } from "./features/booking/MoveDialog";
import { HistoryPanel } from "./features/history/HistoryPanel";
import { IssuesPanel } from "./features/import-issues/IssuesPanel";
import { DayView } from "./features/schedule/DayView";
import { dateOf, hhmm, longDate } from "./shared/format";

export default function App() {
  const [now, setNow] = useState<string | null>(null);
  const [date, setDate] = useState("2026-03-06");
  const [bookings, setBookings] = useState<Booking[]>([]);
  const [students, setStudents] = useState<Student[]>([]);
  const [tutors, setTutors] = useState<Tutor[]>([]);
  const [rooms, setRooms] = useState<string[]>([]);
  const [issues, setIssues] = useState<ImportIssue[]>([]);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [moving, setMoving] = useState<Booking | null>(null);
  const [cancelling, setCancelling] = useState<Booking | null>(null);
  const [historyId, setHistoryId] = useState<string | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    Promise.all([getNow(), getStudents(), getTutors(), getRooms(), getImportIssues()])
      .then(([n, s, t, r, i]) => {
        setNow(n.now); setStudents(s); setTutors(t); setRooms(r); setIssues(i);
      })
      .catch((e: Error) => setLoadError(e.message));
  }, []);

  useEffect(() => {
    getBookings(date).then(setBookings).catch((e: Error) => setLoadError(e.message));
  }, [date, version]);

  const refresh = useCallback(() => setVersion((v) => v + 1), []);

  return (
    <>
      <header>
        <h1>Bright Path · Front desk</h1>
        {now && <span>Now: {longDate(dateOf(now))}, {hhmm(now)} (pinned)</span>}
      </header>
      <main>
        {loadError && <div className="box refusal">{loadError}</div>}
        <IssuesPanel issues={issues} />
        <DayView
          date={date} bookings={bookings} rooms={rooms} now={now} onDate={setDate}
          onMove={setMoving} onCancel={setCancelling} onHistory={(b) => setHistoryId(b.id)}
        />
        {historyId && <HistoryPanel key={historyId + version} bookingId={historyId} onClose={() => setHistoryId(null)} />}
        <BookingForm students={students} tutors={tutors} rooms={rooms} date={date} onChanged={refresh} />
      </main>
      {moving && <MoveDialog booking={moving} rooms={rooms} onClose={() => setMoving(null)} onChanged={refresh} />}
      {cancelling && <CancelDialog booking={cancelling} onClose={() => setCancelling(null)} onChanged={refresh} />}
    </>
  );
}
