using BrightPath.Application.Seed;

namespace BrightPath.Application.Abstractions;

/// <summary>Reads the raw export (never edits or fixes a row).</summary>
public interface IExportSource
{
    ExportData Read();
}

/// <summary>Writes a whole seed plan in one transaction.</summary>
public interface ISeedWriter
{
    Task WriteAsync(SeedPlan plan);
}
