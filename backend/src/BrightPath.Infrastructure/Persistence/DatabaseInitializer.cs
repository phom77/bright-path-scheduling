using Dapper;
using Npgsql;

namespace BrightPath.Infrastructure.Persistence;

/// <summary>Creates, resets and inspects the database schema (embedded schema.sql).</summary>
public class DatabaseInitializer(NpgsqlDataSource db)
{
    private const string ResourceName = "BrightPath.Infrastructure.Persistence.schema.sql";

    public async Task ApplySchemaAsync()
    {
        await using var stream = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} not found.");
        using var reader = new StreamReader(stream);
        var sql = await reader.ReadToEndAsync();

        await using var conn = await db.OpenConnectionAsync();
        await conn.ExecuteAsync(sql);
    }

    /// <summary>Drops everything in the public schema and re-applies schema.sql.</summary>
    public async Task ResetAsync()
    {
        await using (var conn = await db.OpenConnectionAsync())
        {
            await conn.ExecuteAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public;");
        }
        await ApplySchemaAsync();
    }

    /// <summary>True when the schema has not been applied yet (no booking table).</summary>
    public async Task<bool> IsEmptyAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return !await conn.ExecuteScalarAsync<bool>("SELECT to_regclass('public.booking') IS NOT NULL");
    }
}
