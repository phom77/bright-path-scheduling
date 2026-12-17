using BrightPath.Api.Clock;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Bookings;

public record TutorDto(string Id, string Name, string Subject);

public record ImportIssueDto(string RowId, string Rule, string Detail, bool Loaded);

/// <summary>Read-only lookups for the front-desk page.</summary>
public static class LookupEndpoints
{
    public static void MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/now", (TimeProvider clock) =>
            new { now = clock.GetUtcNow().ToOffset(PinnedTimeProvider.LocalOffset) });

        app.MapGet("/tutors", async (NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            return (await conn.QueryAsync<TutorDto>("SELECT id, name, subject FROM tutor ORDER BY id")).ToList();
        });

        app.MapGet("/rooms", async (NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            return (await conn.QueryAsync<string>("SELECT id FROM room ORDER BY id")).ToList();
        });

        app.MapGet("/import-issues", async (NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            return (await conn.QueryAsync<ImportIssueDto>(
                "SELECT row_id AS rowid, rule, detail, loaded FROM import_issue ORDER BY loaded, row_id, rule")).ToList();
        });
    }
}
