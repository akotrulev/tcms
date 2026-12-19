using Microsoft.EntityFrameworkCore.Storage;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The transaction a service runs in: its own, or the caller's when one is open — the Java <c>@Transactional</c> joined whatever
/// was there, and EF throws on a second <c>BeginTransactionAsync</c>. A joined one is committed and disposed by its owner.
/// </summary>
internal sealed class WriteTransaction : IAsyncDisposable
{
    private readonly IDbContextTransaction? owned;

    private WriteTransaction(IDbContextTransaction? owned) => this.owned = owned;

    public static async Task<WriteTransaction> BeginAsync(TcmsDbContext db, CancellationToken cancellationToken) =>
        new(db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null);

    public Task CommitAsync(CancellationToken cancellationToken) => owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => owned?.DisposeAsync() ?? ValueTask.CompletedTask;
}
