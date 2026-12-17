using BrightPath.Application.Abstractions;
using BrightPath.Infrastructure.Clock;
using BrightPath.Infrastructure.Persistence;
using BrightPath.Infrastructure.Seed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BrightPath.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database, the pinned clock and every port the application layer needs.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Db")
            ?? throw new InvalidOperationException("ConnectionStrings:Db is not set.");
        services.AddSingleton(NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<TimeProvider>(PinnedTimeProvider.FromConfiguration(config));
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<IUnitOfWork, PostgresUnitOfWork>();
        services.AddSingleton<ILookupQueries, LookupQueries>();
        services.AddSingleton<IHealthProbe, HealthProbe>();
        services.AddSingleton<ISeedWriter, PostgresSeedWriter>();
        // Resolved only when seeding, so Seed:Path is only required then.
        services.AddSingleton<IExportSource>(_ => new CsvExportSource(config["Seed:Path"]
            ?? throw new InvalidOperationException("Seed:Path is not set; it is required to load the export.")));
        return services;
    }
}
