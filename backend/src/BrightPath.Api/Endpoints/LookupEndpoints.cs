using BrightPath.Application.Abstractions;
using BrightPath.Domain;

namespace BrightPath.Api.Endpoints;

/// <summary>Read-only lookups for the front-desk page.</summary>
public static class LookupEndpoints
{
    public static void MapLookupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/now", (TimeProvider clock) =>
            new { now = clock.GetUtcNow().ToOffset(LocalTime.Offset) });

        app.MapGet("/students", (ILookupQueries q) => q.ListStudentsAsync());
        app.MapGet("/tutors", (ILookupQueries q) => q.ListTutorsAsync());
        app.MapGet("/rooms", (ILookupQueries q) => q.ListRoomsAsync());
        app.MapGet("/import-issues", (ILookupQueries q) => q.ListImportIssuesAsync());
    }
}
