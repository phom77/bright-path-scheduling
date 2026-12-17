using System.Net.Http.Json;
using System.Text.Json;
using BrightPath.Api.Bookings;
using BrightPath.Api.Database;
using BrightPath.Api.Seed;
using Npgsql;

namespace BrightPath.Api.Tests;

/// <summary>Lookup endpoints used by the front-desk page, on the real export at the pinned now.</summary>
public class LookupApiTests : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-03-05T17:00:00+07:00");

    private readonly ApiFactory _factory;
    private NpgsqlDataSource _db = null!;
    private HttpClient _client = null!;

    public LookupApiTests(ApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        _db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(_db).ResetAsync();
        await new SeedLoader(_db).LoadAsync(Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed", Now);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task Now_is_the_pinned_clock_at_plus_7()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/now");
        Assert.Equal(Now, json.GetProperty("now").GetDateTimeOffset());
        Assert.EndsWith("+07:00", json.GetProperty("now").GetString());
    }

    [Fact]
    public async Task Tutors_lists_T1_to_T3()
    {
        var tutors = await _client.GetFromJsonAsync<List<TutorDto>>("/tutors");
        Assert.Contains(tutors!, t => t.Id == "T1");
        Assert.Contains(tutors!, t => t.Id == "T2");
        Assert.Contains(tutors!, t => t.Id == "T3");
    }

    [Fact]
    public async Task Rooms_lists_six()
    {
        var rooms = await _client.GetFromJsonAsync<List<string>>("/rooms");
        Assert.Equal(6, rooms!.Count);
    }

    [Fact]
    public async Task Import_issues_lists_unloaded_first()
    {
        var issues = await _client.GetFromJsonAsync<List<ImportIssueDto>>("/import-issues");
        Assert.Equal(7, issues!.Count);
        Assert.Equal(["L033", "L034"], issues.Take(2).Select(i => i.RowId));
        Assert.All(issues.Take(2), i =>
        {
            Assert.False(i.Loaded);
            Assert.Equal("R-ROOM", i.Rule);
        });
    }
}
