using System.Globalization;
using BrightPath.Application.Abstractions;
using BrightPath.Application.Seed;
using BrightPath.Domain;

namespace BrightPath.Infrastructure.Seed;

/// <summary>Reads lessons_export.csv and tutors.csv from the seed folder; never edits or fixes a row.</summary>
public class CsvExportSource(string seedPath) : IExportSource
{
    public ExportData Read() => new(
        ReadRows(Path.Combine(seedPath, "lessons_export.csv")),
        ReadTutors(Path.Combine(seedPath, "tutors.csv")));

    private static List<ExportRow> ReadRows(string file)
    {
        var rows = new List<ExportRow>();
        foreach (var line in File.ReadLines(file).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var f = line.Split(',', 10);
            if (f.Length != 10) throw new InvalidDataException($"Bad export row: {line}");
            var date = DateOnly.ParseExact(f[1], "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var time = TimeOnly.ParseExact(f[2], "HH:mm", CultureInfo.InvariantCulture);
            var start = new DateTimeOffset(date.ToDateTime(time), LocalTime.Offset);
            var end = start.AddMinutes(int.Parse(f[3], CultureInfo.InvariantCulture));
            DateTimeOffset? cancelledAt = f[8] == ""
                ? null
                : DateTimeOffset.Parse(f[8], CultureInfo.InvariantCulture);
            rows.Add(new ExportRow(f[0], start, end, f[4], f[5], f[6], f[7], cancelledAt, f[9] == "" ? null : f[9]));
        }
        return rows;
    }

    private static List<TutorRow> ReadTutors(string file) =>
        File.ReadLines(file).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Split(','))
            .Select(f => new TutorRow(f[0], f[1], f[2])) // f[3] is a phone number; deliberately not stored
            .ToList();
}
