using System.Globalization;

namespace BrightPath.Api.Bookings;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/students", (BookingService svc) => svc.ListStudentsAsync());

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
    }
}
