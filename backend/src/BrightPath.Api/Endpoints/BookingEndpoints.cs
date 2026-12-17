using System.Globalization;
using BrightPath.Application.Bookings;
using BrightPath.Application.Bookings.Contracts;

namespace BrightPath.Api.Endpoints;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/bookings", async (string? date, BookingService svc) =>
            DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? Results.Ok(await svc.ListByDateAsync(day))
                : Results.BadRequest(new { error = "date must be YYYY-MM-DD." }));

        app.MapPost("/bookings", async (CreateBookingRequest req, BookingService svc) =>
        {
            var result = await svc.CreateAsync(req);
            if (result.Error is { } error) return Results.BadRequest(new { error });
            if (result.Conflict is { } conflict) return Results.Json(conflict, statusCode: StatusCodes.Status409Conflict);
            return Results.Created($"/bookings/{result.Booking!.Id}", result.Booking);
        });

        app.MapPost("/bookings/{id}/move", async (string id, MoveBookingRequest req, BookingService svc) =>
            ToResult(await svc.MoveAsync(id, req)));

        app.MapPost("/bookings/{id}/cancel", async (string id, CancelBookingRequest req, BookingService svc) =>
            ToResult(await svc.CancelAsync(id, req)));

        app.MapGet("/bookings/{id}/changes", async (string id, BookingService svc) =>
            await svc.ListChangesAsync(id) is { } changes ? Results.Ok(changes) : Results.NotFound());
    }

    private static IResult ToResult<T>(ChangeResult<T> result) where T : class
    {
        if (result.IsNotFound) return Results.NotFound();
        if (result.Error is { } error) return Results.BadRequest(new { error });
        if (result.Conflict is { } conflict) return Results.Json(conflict, statusCode: StatusCodes.Status409Conflict);
        return Results.Json(result.Value, statusCode: StatusCodes.Status200OK);
    }
}
