import { useCallback, useEffect, useState } from "react";
import { api, type Booking, type ImportIssue, type Student, type Tutor } from "./api";
import { BookingForm } from "./BookingForm";
import { CancelDialog, MoveDialog } from "./Dialogs";
import { DayView } from "./DayView";
import { History } from "./History";
import { Issues } from "./Issues";
import { dateOf, hhmm, longDate } from "./format";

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
    Promise.all([api.now(), api.students(), api.tutors(), api.rooms(), api.issues()])
      .then(([n, s, t, r, i]) => {
        setNow(n.now); setStudents(s); setTutors(t); setRooms(r); setIssues(i);
      })
      .catch((e: Error) => setLoadError(e.message));
  }, []);

  useEffect(() => {
    api.bookings(date).then(setBookings).catch((e: Error) => setLoadError(e.message));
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
        <Issues issues={issues} />
        <DayView
          date={date} bookings={bookings} rooms={rooms} now={now} onDate={setDate}
          onMove={setMoving} onCancel={setCancelling} onHistory={(b) => setHistoryId(b.id)}
        />
        {historyId && <History key={historyId + version} bookingId={historyId} onClose={() => setHistoryId(null)} />}
        <BookingForm students={students} tutors={tutors} rooms={rooms} date={date} onChanged={refresh} />
      </main>
      {moving && <MoveDialog booking={moving} rooms={rooms} onClose={() => setMoving(null)} onChanged={refresh} />}
      {cancelling && <CancelDialog booking={cancelling} onClose={() => setCancelling(null)} onChanged={refresh} />}
    </>
  );
}
