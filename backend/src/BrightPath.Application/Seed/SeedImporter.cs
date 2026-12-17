using System.Globalization;
using BrightPath.Application.Abstractions;
using BrightPath.Domain;

namespace BrightPath.Application.Seed;

/// <summary>
/// Loads the raw export (data/seed): checks every row, loads what is sound, queues clashing future rows
/// in import_issue, and reports. Never edits or fixes a row.
/// </summary>
public class SeedImporter(IExportSource source, ISeedWriter writer)
{
    public async Task<SeedReport> LoadAsync(DateTimeOffset now)
    {
        var (rows, tutors) = source.Read();

        var issues = new List<(ExportRow Row, string Rule, string Detail)>();
        CheckOverlaps(rows, issues);
        var queued = issues.Where(i => i.Rule is RuleIds.Room or RuleIds.Student && !IsPast(i.Row, now))
            .Select(i => i.Row.Id).ToHashSet();
        CheckLoad(rows, issues);
        CheckOpen(rows, issues);

        var toLoad = rows.Where(r => !queued.Contains(r.Id)).ToList();

        var lessons = toLoad.GroupBy(r => r.Key)
            .Select(g => new SeedLesson(g.Key,
                g.All(r => r.Cancelled) ? LessonStatus.Cancelled : LessonStatus.Scheduled,
                g.Key.End <= now, g.ToList()))
            .ToList();

        var issueRows = issues
            .OrderBy(i => i.Row.Id, StringComparer.Ordinal).ThenBy(i => i.Rule, StringComparer.Ordinal)
            .Select(i => new SeedIssue(i.Row.Id, i.Rule, i.Detail, !queued.Contains(i.Row.Id)))
            .ToList();

        // The next default booking id continues the export's numbering (all imported ids, loaded or not).
        var highest = rows.Max(r => int.Parse(r.Id.TrimStart('L'), CultureInfo.InvariantCulture));

        await writer.WriteAsync(new SeedPlan(tutors, rows.Select(r => r.Student).Distinct().ToList(), lessons, issueRows, highest));
        return new SeedReport(rows.Count, toLoad.Count, queued.Count, issueRows);
    }

    private static bool IsPast(ExportRow r, DateTimeOffset now) => r.End <= now;

    private static string Fmt(DateTimeOffset t) => t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>R-ROOM (room or tutor) and R-STUDENT between different lessons; cancelled rows never clash.</summary>
    private static void CheckOverlaps(IReadOnlyList<ExportRow> rows, List<(ExportRow, string, string)> issues)
    {
        var active = rows.Where(r => !r.Cancelled).ToList();
        var seen = new HashSet<(string, string)>();
        void Add(ExportRow r, string rule, string detail)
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
                    Add(a, RuleIds.Room, detail);
                    Add(b, RuleIds.Room, detail);
                }
                else if (a.Room == b.Room)
                {
                    var detail = $"{a.Room} is booked twice at {when} ({a.Id}, {b.Id})";
                    Add(a, RuleIds.Room, detail);
                    Add(b, RuleIds.Room, detail);
                }

                if (a.Student == b.Student)
                {
                    var detail = $"{a.Student} is in two lessons at {when} ({a.Id}, {b.Id})";
                    Add(a, RuleIds.Student, detail);
                    Add(b, RuleIds.Student, detail);
                }
            }
    }

    /// <summary>R-LOAD: more than 6 lessons for a tutor on a local day; flagged on the day's last lesson.</summary>
    private static void CheckLoad(IReadOnlyList<ExportRow> rows, List<(ExportRow, string, string)> issues)
    {
        var perDay = rows.Where(r => !r.Cancelled)
            .GroupBy(r => (r.Tutor, Day: DateOnly.FromDateTime(r.Start.DateTime)));
        foreach (var day in perDay)
        {
            var lessons = day.GroupBy(r => r.Key).ToList();
            if (lessons.Count <= BookingRules.MaxLessonsPerTutorDay) continue;
            var last = lessons.OrderBy(l => l.Key.Start).ThenBy(l => l.Key.End).Last();
            var row = last.OrderBy(r => r.Id, StringComparer.Ordinal).First();
            issues.Add((row, RuleIds.Load,
                $"{day.Key.Tutor} has {lessons.Count} lessons on {day.Key.Day:yyyy-MM-dd} (max {BookingRules.MaxLessonsPerTutorDay})"));
        }
    }

    /// <summary>R-OPEN: closed on Mondays; open 09:00-21:00.</summary>
    private static void CheckOpen(IReadOnlyList<ExportRow> rows, List<(ExportRow, string, string)> issues)
    {
        foreach (var r in rows)
        {
            if (r.Start.DayOfWeek == DayOfWeek.Monday)
                issues.Add((r, RuleIds.Open, $"The centre is closed on Mondays ({r.Start:yyyy-MM-dd})"));
            else if (!BookingRules.IsOpen(r.Start, (int)(r.End - r.Start).TotalMinutes))
            {
                var start = TimeOnly.FromDateTime(r.Start.DateTime);
                var end = TimeOnly.FromDateTime(r.End.DateTime);
                issues.Add((r, RuleIds.Open, $"Lesson {start:HH:mm}-{end:HH:mm} is outside opening hours 09:00-21:00"));
            }
        }
    }
}
