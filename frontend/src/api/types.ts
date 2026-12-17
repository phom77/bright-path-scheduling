export interface Student { id: string; name: string }
export interface Tutor { id: string; name: string; subject: string }
export interface ImportIssue { rowId: string; rule: string; detail: string; loaded: boolean }
export type Status = "booked" | "cancelled" | "no_show";
export interface Booking {
  id: string; lessonId: string; studentName: string; tutorId: string; roomId: string;
  startsAt: string; endsAt: string; status: Status; legacy: boolean; note: string | null;
}
export interface BookingResult {
  id: string; lessonId: string; studentId: string; studentName: string; tutorId: string;
  roomId: string; startsAt: string; endsAt: string; status: Status;
  afterCutoff?: boolean; lateCancellation?: boolean;
}
export interface Snapshot { roomId: string; startsAt: string; endsAt: string; status: string }
export interface Change {
  kind: "booked" | "moved" | "cancelled"; changedAt: string; actor: string; reason: string | null;
  before: Snapshot | null; after: Snapshot; afterCutoff: boolean;
}
export interface Refusal { rule: string; message: string; conflictsWith: string[] }

export class ApiError extends Error {
  constructor(public status: number, message: string, public refusal?: Refusal) {
    super(message);
  }
}

async function request<T>(url: string, body?: unknown): Promise<T> {
  const res = await fetch(url, body === undefined ? undefined : {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
  if (res.ok) return (await res.json()) as T;
  const data = await res.json().catch(() => null);
  if (res.status === 409 && data) throw new ApiError(409, data.message ?? "Conflict", data as Refusal);
  throw new ApiError(res.status, data?.error ?? `Request failed (${res.status})`);
}

export interface NewBooking {
  studentId: string; tutorId: string; roomId: string; startsAt: string;
  durationMin: number; actor: string; note?: string;
}
export interface MoveRequest { startsAt: string; roomId?: string; durationMin?: number; actor: string; reason?: string }
export interface CancelRequest { cancelledBy: "family" | "centre"; actor: string; reason?: string }

export const api = {
  now: () => request<{ now: string }>("/now"),
  students: () => request<Student[]>("/students"),
  tutors: () => request<Tutor[]>("/tutors"),
  rooms: () => request<string[]>("/rooms"),
  issues: () => request<ImportIssue[]>("/import-issues"),
  bookings: (date: string) => request<Booking[]>(`/bookings?date=${date}`),
  changes: (id: string) => request<Change[]>(`/bookings/${id}/changes`),
  book: (b: NewBooking) => request<BookingResult>("/bookings", b),
  move: (id: string, b: MoveRequest) => request<BookingResult>(`/bookings/${id}/move`, b),
  cancel: (id: string, b: CancelRequest) => request<BookingResult>(`/bookings/${id}/cancel`, b),
};
