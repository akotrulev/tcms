using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Work that must run only once the caller's transaction has committed — the Java
/// <c>TransactionSynchronization.afterCommit</c>. With no transaction open on the context, the work runs at once; inside
/// one, it runs when that transaction commits, before <c>CommitAsync</c> returns, and is dropped when it rolls back or
/// fails. Scoped: one per <see cref="TcmsDbContext"/>, as the context's own interceptor.
/// </summary>
/// <remarks>
/// Queued work is tied to the <see cref="DbTransaction"/> it was queued under, so a transaction disposed without a commit
/// or a rollback cannot hand its work to the next one. The work must not throw: the commit it follows is already durable,
/// and an exception here would surface as a failed commit that was not one.
/// </remarks>
public sealed class AfterCommit : DbTransactionInterceptor
{
    private readonly List<(DbTransaction Transaction, Func<CancellationToken, Task> Work)> queued = [];

    /// <summary>Runs <paramref name="work"/> after <paramref name="db"/>'s current transaction commits, or now when there is none.</summary>
    public Task RunAsync(TcmsDbContext db, Func<CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(work);
        if (db.Database.CurrentTransaction is not { } transaction)
        {
            return work(cancellationToken);
        }

        queued.Add((transaction.GetDbTransaction(), work));
        return Task.CompletedTask;
    }

    public override async Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        foreach (var work in Take(transaction))
        {
            await work(cancellationToken);
        }
    }

    /// <exception cref="InvalidOperationException">Work was queued for a transaction committed synchronously: running it
    /// would block on I/O, and dropping it would lose it silently.</exception>
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (Take(transaction).Count > 0)
        {
            throw new InvalidOperationException(
                "A transaction with after-commit work was committed synchronously; commit it with CommitAsync.");
        }
    }

    public override Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Take(transaction);
        return Task.CompletedTask;
    }

    public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => Take(transaction);

    public override Task TransactionFailedAsync(
        DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Take(transaction);
        return Task.CompletedTask;
    }

    public override void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData) => Take(transaction);

    private List<Func<CancellationToken, Task>> Take(DbTransaction transaction)
    {
        var mine = queued.Where(entry => ReferenceEquals(entry.Transaction, transaction)).Select(entry => entry.Work).ToList();
        queued.RemoveAll(entry => ReferenceEquals(entry.Transaction, transaction) || entry.Transaction.Connection is null);
        return mine;
    }
}
