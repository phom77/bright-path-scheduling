namespace BrightPath.Application.Abstractions;

/// <summary>Opens a database transaction; dispose without committing to roll back.</summary>
public interface IUnitOfWork
{
    Task<IBookingTransaction> BeginAsync();
}

public interface IBookingTransaction : IBookingRepository, IAsyncDisposable
{
    Task CommitAsync();
}
