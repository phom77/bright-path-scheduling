using System.Text;

namespace BrightPath.Application.Seed;

/// <summary>One export row that broke a rule; Loaded says whether the row was still loaded.</summary>
public record SeedIssue(string RowId, string Rule, string Detail, bool Loaded);

public record SeedReport(int RowsIn, int Loaded, int Queued, IReadOnlyList<SeedIssue> Issues)
{
    /// <summary>Plain text: rows in = loaded + queued, then one line per issue.</summary>
    public string ToText()
    {
        var sb = new StringBuilder();
        sb.Append($"{RowsIn} rows in = {Loaded} loaded + {Queued} queued for a decision");
        foreach (var i in Issues)
            sb.Append($"\n{i.RowId,-5} {i.Rule,-10} {(i.Loaded ? "loaded    " : "not loaded")}  {i.Detail}");
        return sb.ToString();
    }
}
