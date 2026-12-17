using System.Globalization;
using BrightPath.Api.Clock;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Seed;

/// <summary>
/// Loads the raw export (data/seed) into the database: checks every row, loads what is sound,
/// queues clashing future rows in import_issue, and reports. Never edits or fixes a row.
/// </summary>
public class SeedLoader(NpgsqlDataSource db)
{
    private const int MaxLessonsPerDay = 6;
    private static readonly TimeOnly Opens = new(9, 0);
    private static readonly TimeOnly Closes = new(21, 0);

    private record Row(string Id, DateTimeOffset Start, DateTimeOffset End, string Student, string Tutor,
        string Room, string Status, DateTimeOffset? CancelledAt, string? Note)
    {
        public bool Cancelled => Status == "cancelled";
        public LessonKey Key => new(Tutor, Room, Start, End);
    }

    private record struct LessonKey(string Tutor, string Room, DateTimeOffset Start, DateTimeOffset End);

    public async Task<SeedReport> LoadAsync(string seedPath, DateTimeOffset now)
    {
        var rows = ReadRows(Path.Combine(seedPath, "lessons_export.csv"));
        var tutors = ReadTutors(Path.Combine(seedPath, "tutors.csv"));

        var issues = new List<(Row Row, string Rule, string Detail)>();
        CheckOverlaps(rows, issues);
        var queued = issues.Where(i => i.Rule is "R-ROOM" or "R-STUDENT" && !IsPast(i.Row, now))
            .Select(i => i.Row.Id).ToHashSet();
        CheckLoad(rows, issues);
        CheckOpen(rows, issues);

        var toLoad = rows.Where(r => !queued.Contains(r.Id)).ToList();

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        foreach (var t in tutors)
            await conn.ExecuteAsync("INSERT INTO tutor (id, name, subject) VALUES (@Id, @Name, @Subject)", t, tx);

        var studentIds = new Dictionary<string, long>();
        foreach (var name in rows.Select(r => r.Student).Distinct())
            studentIds[name] = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO student (name) VALUES (@name) RETURNING id", new { name }, tx);

        foreach (var lesson in toLoad.GroupBy(r => r.Key))
        {
            var key = lesson.Key;
            var legacy = key.End <= now;
            var status = lesson.All(r => r.Cancelled) ? "cancelled" : "scheduled";
            var lessonId = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at, status, legacy) " +
                "VALUES (@Tutor, @Room, @Start, @End, @status, @legacy) RETURNING id",
                new { key.Tutor, key.Room, Start = key.Start.ToUniversalTime(), End = key.End.ToUniversalTime(), status, legacy }, tx);
            foreach (var r in lesson)
                await conn.ExecuteAsync(
                    "INSERT INTO booking (id, lesson_id, starts_at, ends_at, student_id, status, cancelled_at, note, legacy) " +
                    "VALUES (@Id, @lessonId, @Start, @End, @studentId, @Status, @CancelledAt, @Note, @legacy)",
                    new
                    {
                        r.Id,
                        lessonId,
                        Start = r.Start.ToUniversalTime(),
                        End = r.End.ToUniversalTime(),
                        studentId = studentIds[r.Student],
                        r.Status,
                        CancelledAt = r.CancelledAt?.ToUniversalTime(),
                        r.Note,
                        legacy,
                    }, tx);
        }

        var issueRows = issues
            .OrderBy(i => i.Row.Id, StringComparer.Ordinal).ThenBy(i => i.Rule, StringComparer.Ordinal)
            .Select(i => new SeedIssue(i.Row.Id, i.Rule, i.Detail, !queued.Contains(i.Row.Id)))
            .ToList();
        foreach (var i in issueRows)
            await conn.ExecuteAsync(
                "INSERT INTO import_issue (row_id, rule, detail, loaded) VALUES (@RowId, @Rule, @Detail, @Loaded)", i, tx);

        // The next default booking id continues the export's numbering (all imported ids, loaded or not).
        var highest = rows.Max(r => int.Parse(r.Id.TrimStart('L'), CultureInfo.InvariantCulture));
        await conn.ExecuteAsync("SELECT setval('booking_number', @highest)", new { highest }, tx);

        await tx.CommitAsync();
        return new SeedReport(rows.Count, toLoad.Count, queued.Count, issueRows);
    }

    private static bool IsPast(Row r, DateTimeOffset now) => r.End <= now;

    private static string Fmt(DateTimeOffset t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>R-ROOM (room or tutor) and R-STUDENT between different lessons; cancelled rows never clash.</summary>
    private static void CheckOverlaps(List<Row> rows, List<(Row, string, string)> issues)
    {
        var active = rows.Where(r => !r.Cancelled).ToList();
        var seen = new HashSet<(string, string)>();
        void Add(Row r, string rule, string detail)
        {
            if (seen.Add((r.Id, rule))) issues.Add((r, rule, detail));
        }

        for (var i = 0; i < active.Count; i++)
            for (var j = i + 1; j < active.Count; j++)
            {
                var a = active[i];
                var b = active[j];
                if (a.Key == b.Key || a.Start >= b.End || b.Start >= a.End) continue;
                var when = Fmt(a.Start < b.Start ? a.Start : b.Start);

                if (a.Tutor == b.Tutor)
                {
                    var detail = a.Room == b.Room
                        ? $"{a.Tutor} has two overlapping lessons in {a.Room} ({a.Id}, {b.Id}) at {when}"
                        : $"{a.Tutor} is in {a.Room} and {b.Room} at {when} ({a.Id}, {b.Id})";
                    Add(a, "R-ROOM", detail);
                    Add(b, "R-ROOM", detail);
                }
                else if (a.Room == b.Room)
                {
                    var detail = $"{a.Room} is booked twice at {when} ({a.Id}, {b.Id})";
                    Add(a, "R-ROOM", detail);
                    Add(b, "R-ROOM", detail);
                }

                if (a.Student == b.Student)
                {
                    var detail = $"{a.Student} is in two lessons at {when} ({a.Id}, {b.Id})";
                    Add(a, "R-STUDENT", detail);
                    Add(b, "R-STUDENT", detail);
                }
            }
    }

    /// <summary>R-LOAD: more than 6 lessons for a tutor on a local day; flagged on the day's last lesson.</summary>
    private static void CheckLoad(List<Row> rows, List<(Row, string, string)> issues)
    {
        var perDay = rows.Where(r => !r.Cancelled)
            .GroupBy(r => (r.Tutor, Day: DateOnly.FromDateTime(r.Start.DateTime)));
        foreach (var day in perDay)
        {
            var lessons = day.GroupBy(r => r.Key).ToList();
            if (lessons.Count <= MaxLessonsPerDay) continue;
            var last = lessons.OrderBy(l => l.Key.Start).ThenBy(l => l.Key.End).Last();
            var row = last.OrderBy(r => r.Id, StringComparer.Ordinal).First();
            issues.Add((row, "R-LOAD",
                $"{day.Key.Tutor} has {lessons.Count} lessons on {day.Key.Day:yyyy-MM-dd} (max {MaxLessonsPerDay})"));
        }
    }

    /// <summary>R-OPEN: closed on Mondays; open 09:00-21:00.</summary>
    private static void CheckOpen(List<Row> rows, List<(Row, string, string)> issues)
    {
        foreach (var r in rows)
        {
            var start = TimeOnly.FromDateTime(r.Start.DateTime);
            var end = TimeOnly.FromDateTime(r.End.DateTime);
            var crossesMidnight = r.End.Date != r.Start.Date;
            if (r.Start.DayOfWeek == DayOfWeek.Monday)
                issues.Add((r, "R-OPEN", $"The centre is closed on Mondays ({r.Start:yyyy-MM-dd})"));
            else if (start < Opens || end > Closes || crossesMidnight)
                issues.Add((r, "R-OPEN", $"Lesson {start:HH:mm}-{end:HH:mm} is outside opening hours 09:00-21:00"));
        }
    }

    private static List<Row> ReadRows(string file)
    {
        var rows = new List<Row>();
        foreach (var line in File.ReadLines(file).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var f = line.Split(',', 10);
            if (f.Length != 10) throw new InvalidDataException($"Bad export row: {line}");
            var date = DateOnly.ParseExact(f[1], "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var time = TimeOnly.ParseExact(f[2], "HH:mm", CultureInfo.InvariantCulture);
            var start = new DateTimeOffset(date.ToDateTime(time), PinnedTimeProvider.LocalOffset);
            var end = start.AddMinutes(int.Parse(f[3], CultureInfo.InvariantCulture));
            DateTimeOffset? cancelledAt = f[8] == ""
                ? null
                : DateTimeOffset.Parse(f[8], CultureInfo.InvariantCulture);
            rows.Add(new Row(f[0], start, end, f[4], f[5], f[6], f[7], cancelledAt, f[9] == "" ? null : f[9]));
        }
        return rows;
    }

    private static List<TutorRow> ReadTutors(string file) =>
        File.ReadLines(file).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Split(','))
            .Select(f => new TutorRow(f[0], f[1], f[2])) // f[3] is a phone number; deliberately not stored
            .ToList();

    private record TutorRow(string Id, string Name, string Subject);
}
