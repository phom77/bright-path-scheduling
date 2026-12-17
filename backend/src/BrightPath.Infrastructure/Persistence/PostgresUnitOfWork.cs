using BrightPath.Application.Abstractions;
using Npgsql;

namespace BrightPath.Infrastructure.Persistence;

public class PostgresUnitOfWork(NpgsqlDataSource db) : IUnitOfWork
{
    public async Task<IBookingTransaction> BeginAsync()
    {
        var conn = await db.OpenConnectionAsync();
        var tx = await conn.BeginTransactionAsync();
        return new BookingTransaction(conn, tx);
    }
}
