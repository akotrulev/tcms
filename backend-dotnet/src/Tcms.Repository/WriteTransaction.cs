using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository;

/// <summary>
/// The transaction a write service runs in: its own, or the caller's. The Java services were <c>@Transactional</c> and joined whatever was open,
/// so <c>FeatureImportService</c> could call four of them inside one transaction and a raced key rolled the whole folder back. EF has no ambient
/// transaction, and a second <c>BeginTransactionAsync</c> on an open one throws, so every service that an import composes opens through
/// <see cref="BeginAsync"/>: it begins when none is open and otherwise joins, in which case <see cref="CommitAsync"/> and disposal are the
/// owner's.
/// </summary>
internal sealed class WriteTransaction : IAsyncDisposable
{
    private readonly IDbContextTransaction transaction;
    private readonly bool owned;

    private WriteTransaction(IDbContextTransaction transaction, bool owned)
    {
        this.transaction = transaction;
        this.owned = owned;
    }

    /// <summary>Whether this joined a transaction that was already open.</summary>
    public bool Joined => !owned;

    public static async Task<WriteTransaction> BeginAsync(TcmsDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Database.CurrentTransaction is { } open
            ? new WriteTransaction(open, owned: false)
            : new WriteTransaction(await db.Database.BeginTransactionAsync(cancellationToken), owned: true);
    }

    public Task CommitAsync(CancellationToken cancellationToken) => owned ? transaction.CommitAsync(cancellationToken) : Task.CompletedTask;

    /// <summary>A joined write cannot roll the caller's transaction back on its own: the caller decides, by not committing.</summary>
    public Task RollbackAsync(CancellationToken cancellationToken) =>
        owned
            ? transaction.RollbackAsync(cancellationToken)
            : throw new InvalidOperationException("A write that joined a transaction cannot roll it back; let the exception reach its owner.");

    public ValueTask DisposeAsync() => owned ? transaction.DisposeAsync() : ValueTask.CompletedTask;
}
