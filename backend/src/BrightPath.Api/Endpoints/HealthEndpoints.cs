using BrightPath.Application.Abstractions;

namespace BrightPath.Api.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (IHealthProbe probe) =>
        {
            await probe.PingAsync();
            return Results.Ok(new { status = "ok" });
        });
    }
}
