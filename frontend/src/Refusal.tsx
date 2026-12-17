import { ApiError } from "./api";

const TITLES: Record<string, string> = {
  "R-STUDENT": "This student already has a lesson at that time",
  "R-ROOM": "Room or tutor already taken",
  "R-LOAD": "Tutor already has 6 lessons that day",
  "R-OPEN": "Outside opening hours (Tue–Sun, 09:00–21:00)",
  "R-PAST": "That time has already passed",
  "R-PAIR": "That lesson already has 2 students",
  "NOT-ACTIVE": "This booking can no longer be changed",
};

export function ErrorBox({ error }: { error: unknown }) {
  if (!(error instanceof ApiError)) {
    return <div className="box refusal">{error instanceof Error ? error.message : String(error)}</div>;
  }
  const r = error.refusal;
  if (!r) return <div className="box refusal">{error.message}</div>;
  return (
    <div className="box refusal" role="alert">
      <strong>{TITLES[r.rule] ?? r.rule}</strong>
      <div>{r.message}</div>
      {r.conflictsWith?.length > 0 && <div>Clashes with: {r.conflictsWith.join(", ")}</div>}
    </div>
  );
}
