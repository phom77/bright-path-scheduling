import { useState } from "react";
import { createBooking } from "../../api/endpoints";
import type { BookingResult, Student, Tutor } from "../../api/types";
import { toIso } from "../../shared/format";
import { ErrorBox } from "./RefusalBox";

interface Props { students: Student[]; tutors: Tutor[]; rooms: string[]; date: string; onChanged: () => void }

export function BookingForm({ students, tutors, rooms, date, onChanged }: Props) {
  const [studentId, setStudentId] = useState("");
  const [tutorId, setTutorId] = useState("");
  const [roomId, setRoomId] = useState("");
  const [day, setDay] = useState<string | null>(null);
  const [time, setTime] = useState("10:00");
  const [durationMin, setDuration] = useState(60);
  const [actor, setActor] = useState("Mai");
  const [note, setNote] = useState("");
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<BookingResult | null>(null);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setDone(null);
    try {
      const r = await createBooking({
        studentId: studentId || students[0]?.id, tutorId: tutorId || tutors[0]?.id,
        roomId: roomId || rooms[0], startsAt: toIso(day ?? date, time), durationMin, actor,
        note: note || undefined,
      });
      setDone(r);
      onChanged();
    } catch (err) {
      setError(err);
    }
  }

  return (
    <section className="panel">
      <h2>Book a lesson</h2>
      <form onSubmit={submit} className="form">
        <label>Student
          <select value={studentId || students[0]?.id || ""} onChange={(e) => setStudentId(e.target.value)}>
            {students.map((s) => <option key={s.id} value={s.id}>{s.name} ({s.id})</option>)}
          </select>
        </label>
        <label>Tutor
          <select value={tutorId || tutors[0]?.id || ""} onChange={(e) => setTutorId(e.target.value)}>
            {tutors.map((t) => <option key={t.id} value={t.id}>{t.name} · {t.subject} ({t.id})</option>)}
          </select>
        </label>
        <label>Room
          <select value={roomId || rooms[0] || ""} onChange={(e) => setRoomId(e.target.value)}>
            {rooms.map((r) => <option key={r}>{r}</option>)}
          </select>
        </label>
        <label>Date
          <input type="date" value={day ?? date} onChange={(e) => setDay(e.target.value)} required />
        </label>
        <label>Start time
          <input type="time" value={time} onChange={(e) => setTime(e.target.value)} required />
        </label>
        <label>Duration
          <select value={durationMin} onChange={(e) => setDuration(Number(e.target.value))}>
            <option value={60}>60 min</option>
            <option value={90}>90 min</option>
          </select>
        </label>
        <label>Your name
          <input value={actor} onChange={(e) => setActor(e.target.value)} required />
        </label>
        <label>Note
          <input value={note} onChange={(e) => setNote(e.target.value)} />
        </label>
        <button type="submit" className="primary">Book</button>
      </form>
      {done && (
        <div className="box success">
          Booked {done.id} — {done.studentName}.
          {done.afterCutoff && <span className="badge amber">After cut-off — tell the tutor</span>}
        </div>
      )}
      {error != null && <ErrorBox error={error} />}
    </section>
  );
}
