import { get, send } from "./client";
import type {
  Booking, BookingResult, CancelRequest, Change, ImportIssue, MoveRequest, NewBooking, Student, Tutor,
} from "./types";

export const getNow = () => get<{ now: string }>("/now");
export const getStudents = () => get<Student[]>("/students");
export const getTutors = () => get<Tutor[]>("/tutors");
export const getRooms = () => get<string[]>("/rooms");
export const getImportIssues = () => get<ImportIssue[]>("/import-issues");
export const getBookings = (date: string) => get<Booking[]>(`/bookings?date=${date}`);
export const getChanges = (id: string) => get<Change[]>(`/bookings/${id}/changes`);
export const createBooking = (b: NewBooking) => send<BookingResult>("/bookings", b);
export const moveBooking = (id: string, b: MoveRequest) => send<BookingResult>(`/bookings/${id}/move`, b);
export const cancelBooking = (id: string, b: CancelRequest) => send<BookingResult>(`/bookings/${id}/cancel`, b);
