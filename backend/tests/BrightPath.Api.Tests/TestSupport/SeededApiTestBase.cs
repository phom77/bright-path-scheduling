using System.Net.Http.Json;
using BrightPath.Application.Lookups;
using BrightPath.Application.Seed;
using BrightPath.Infrastructure.Persistence;
using BrightPath.Infrastructure.Seed;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests.TestSupport;

/// <summary>Resets the test database, loads the real export at the pinned now and exposes an API client.</summary>
public abstract class SeededApiTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-03-05T17:00:00+07:00");

    protected NpgsqlDataSource Db { get; private set; } = null!;
    protected HttpClient Client { get; private set; } = null!;
    protected Dictionary<string, long> Students { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        Db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(Db).ResetAsync();
        await new SeedImporter(new CsvExportSource(Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed"),
            new PostgresSeedWriter(Db)).LoadAsync(Now);
        // The DB is already seeded, so the app's startup seeding is skipped.
        Client = factory.CreateClient();
        var students = await Client.GetFromJsonAsync<List<StudentDto>>("/students");
        Students = students!.ToDictionary(s => s.Name, s => s.Id);
    }

    public async Task DisposeAsync() => await Db.DisposeAsync();

    protected async Task<T> Scalar<T>(string sql, object? args = null)
    {
        await using var conn = await Db.OpenConnectionAsync();
        return await conn.ExecuteScalarAsync<T>(sql, args) ?? throw new InvalidOperationException("no row");
    }
}
