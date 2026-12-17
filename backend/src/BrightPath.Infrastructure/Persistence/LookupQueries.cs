using BrightPath.Application.Abstractions;
using BrightPath.Application.Lookups;
using Dapper;
using Npgsql;

namespace BrightPath.Infrastructure.Persistence;

public class LookupQueries(NpgsqlDataSource db) : ILookupQueries
{
    public async Task<List<StudentDto>> ListStudentsAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<StudentDto>("SELECT id, name FROM student ORDER BY name, id")).ToList();
    }

    public async Task<List<TutorDto>> ListTutorsAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<TutorDto>("SELECT id, name, subject FROM tutor ORDER BY id")).ToList();
    }

    public async Task<List<string>> ListRoomsAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<string>("SELECT id FROM room ORDER BY id")).ToList();
    }

    public async Task<List<ImportIssueDto>> ListImportIssuesAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<ImportIssueDto>(
            "SELECT row_id AS rowid, rule, detail, loaded FROM import_issue ORDER BY loaded, row_id, rule")).ToList();
    }
}

public class HealthProbe(NpgsqlDataSource db) : IHealthProbe
{
    public async Task PingAsync()
    {
        await using var cmd = db.CreateCommand("SELECT 1");
        await cmd.ExecuteScalarAsync();
    }
}
