using BrightPath.Api.Endpoints;
using BrightPath.Application.Bookings;
using BrightPath.Application.Seed;
using BrightPath.Infrastructure;
using BrightPath.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<BookingService>();
builder.Services.AddSingleton<SeedImporter>();

var app = builder.Build();

Task<SeedReport> LoadSeedAsync() =>
    app.Services.GetRequiredService<SeedImporter>().LoadAsync(app.Services.GetRequiredService<TimeProvider>().GetUtcNow());

if (args.Contains("seed"))
{
    // `make seed`: reset the database, reload the export, print the report, no web server.
    await app.Services.GetRequiredService<DatabaseInitializer>().ResetAsync();
    Console.WriteLine((await LoadSeedAsync()).ToText());
    return;
}

var initializer = app.Services.GetRequiredService<DatabaseInitializer>();
if (await initializer.IsEmptyAsync())
{
    await initializer.ApplySchemaAsync();
    var report = await LoadSeedAsync();
    app.Logger.LogInformation("Seed loaded:\n{Report}", report.ToText());
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthEndpoints();
app.MapBookingEndpoints();
app.MapLookupEndpoints();

app.Run();

// Lets WebApplicationFactory<Program> in the test project find the entry point.
public partial class Program;
