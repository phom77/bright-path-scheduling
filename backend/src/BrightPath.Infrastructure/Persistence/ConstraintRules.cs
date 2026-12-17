using BrightPath.Application.Abstractions;
using BrightPath.Domain;
using Npgsql;

namespace BrightPath.Infrastructure.Persistence;

/// <summary>Maps a violated schema constraint to the rule it enforces (see schema.sql).</summary>
public static class ConstraintRules
{
    public const string LessonRoomNoOverlap = "lesson_room_no_overlap";
    public const string LessonTutorNoOverlap = "lesson_tutor_no_overlap";
    public const string BookingLessonStudentKey = "booking_lesson_student_key";

    public static bool IsRuleViolation(PostgresException ex) =>
        ex.SqlState == PostgresErrorCodes.ExclusionViolation
        || (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == BookingLessonStudentKey);

    public static RuleViolationException ToViolation(PostgresException ex) => ex.ConstraintName switch
    {
        LessonRoomNoOverlap => new(RuleIds.Room, "The room is already in use at that time.", ClashKind.Room),
        LessonTutorNoOverlap => new(RuleIds.Room, "The tutor is already teaching at that time.", ClashKind.Tutor),
        _ => new(RuleIds.Student, "The student already has a lesson at that time.", ClashKind.Student),
    };
}
