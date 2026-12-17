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

export interface NewBooking {
  studentId: string; tutorId: string; roomId: string; startsAt: string;
  durationMin: number; actor: string; note?: string;
}
export interface MoveRequest { startsAt: string; roomId?: string; durationMin?: number; actor: string; reason?: string }
export interface CancelRequest { cancelledBy: "family" | "centre"; actor: string; reason?: string }
