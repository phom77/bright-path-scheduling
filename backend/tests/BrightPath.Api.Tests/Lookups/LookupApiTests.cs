using System.Net.Http.Json;
using System.Text.Json;
using BrightPath.Application.Lookups;
using BrightPath.Api.Tests.TestSupport;
using Npgsql;

namespace BrightPath.Api.Tests.Lookups;

/// <summary>Lookup endpoints used by the front-desk page, on the real export at the pinned now.</summary>
public class LookupApiTests(ApiFactory factory) : SeededApiTestBase(factory), IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Now_is_the_pinned_clock_at_plus_7()
    {
        var json = await Client.GetFromJsonAsync<JsonElement>("/now");
        Assert.Equal(Now, json.GetProperty("now").GetDateTimeOffset());
        Assert.EndsWith("+07:00", json.GetProperty("now").GetString());
    }

    [Fact]
    public async Task Tutors_lists_T1_to_T3()
    {
        var tutors = await Client.GetFromJsonAsync<List<TutorDto>>("/tutors");
        Assert.Contains(tutors!, t => t.Id == "T1");
        Assert.Contains(tutors!, t => t.Id == "T2");
        Assert.Contains(tutors!, t => t.Id == "T3");
    }

    [Fact]
    public async Task Rooms_lists_six()
    {
        var rooms = await Client.GetFromJsonAsync<List<string>>("/rooms");
        Assert.Equal(6, rooms!.Count);
    }

    [Fact]
    public async Task Import_issues_lists_unloaded_first()
    {
        var issues = await Client.GetFromJsonAsync<List<ImportIssueDto>>("/import-issues");
        Assert.Equal(7, issues!.Count);
        Assert.Equal(["L033", "L034"], issues.Take(2).Select(i => i.RowId));
        Assert.All(issues.Take(2), i =>
        {
            Assert.False(i.Loaded);
            Assert.Equal("R-ROOM", i.Rule);
        });
    }
}
