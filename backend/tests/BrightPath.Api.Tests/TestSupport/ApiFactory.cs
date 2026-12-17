using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BrightPath.Api.Tests.TestSupport;

/// <summary>Runs the API in-process against the test database (the db-test compose service).</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var testDb = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        builder.UseSetting("ConnectionStrings:Db", testDb);
        builder.UseSetting("Seed:Path", Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed");
    }
}
