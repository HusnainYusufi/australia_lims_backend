namespace PracticePlatform.Application.Abstractions;

/// <summary>
/// Commits a business operation atomically. The implementation runs the full
/// persistence pipeline: tenant guards, audit stamping, soft-delete conversion
/// and hash-chained audit events, all in one transaction.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
