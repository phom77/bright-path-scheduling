using BrightPath.Api.Bookings;
using BrightPath.Api.Clock;
using BrightPath.Api.Database;
using BrightPath.Api.Seed;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Db")
    ?? throw new InvalidOperationException("ConnectionStrings:Db is not set.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<TimeProvider>(PinnedTimeProvider.FromConfiguration(builder.Configuration));
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<SeedLoader>();
builder.Services.AddSingleton<BookingService>();

var app = builder.Build();

async Task<SeedReport> LoadSeedAsync()
{
    var seedPath = app.Configuration["Seed:Path"]
        ?? throw new InvalidOperationException("Seed:Path is not set; it is required to load the export.");
    return await app.Services.GetRequiredService<SeedLoader>()
        .LoadAsync(seedPath, app.Services.GetRequiredService<TimeProvider>().GetUtcNow());
}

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

app.MapGet("/health", async (NpgsqlDataSource db) =>
{
    await using var cmd = db.CreateCommand("SELECT 1");
    await cmd.ExecuteScalarAsync();
    return Results.Ok(new { status = "ok" });
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapBookingEndpoints();
app.MapLookupEndpoints();

app.Run();

// Lets WebApplicationFactory<Program> in the test project find the entry point.
public partial class Program;
