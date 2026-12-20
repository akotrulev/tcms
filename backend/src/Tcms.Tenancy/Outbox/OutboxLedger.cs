using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>
/// Every write the outbox makes to its own rows — the Java <c>OutboxLedger</c>. Each method is its own short
/// transaction over one row locked <c>FOR UPDATE</c>: read it, move one transition, commit.
/// </summary>
/// <remarks>
/// <para>Separate from the handler's work, because the failure path is the one that must survive: recorded in the
/// handler's transaction, the attempt count and the error would roll back with it, and the row would retry for ever
/// with a table that says nothing ever went wrong.</para>
/// <para>The lock guards the claim, not the delivery — it is held for one <c>UPDATE</c>. What keeps two workers off
/// one slow delivery is the lease the claim writes, visible to every worker once it commits.</para>
/// <para>Reads through the scope's <see cref="TcmsDbContext"/>, whose change tracker each method clears first, so a
/// row is always re-read under its lock rather than trusted from an earlier read.</para>
/// </remarks>
public sealed class OutboxLedger(TcmsDbContext db, IOptions<OutboxOptions> options)
{
    /// <summary>Takes row <paramref name="entryId"/> for one attempt if it is still due; null when somebody else has it.</summary>
    public Task<OutboxMessage?> ClaimAsync(Guid entryId, DateTimeOffset now, CancellationToken cancellationToken) =>
        SettleAsync(
            entryId,
            entry => entry.TryClaim(now, options.Value.Lease) ? entry.ToMessage() : null,
            cancellationToken);

    /// <summary>Delivered. Terminal.</summary>
    public Task SucceededAsync(Guid entryId, CancellationToken cancellationToken) =>
        SettleAsync(entryId, entry => entry.Succeeded(), cancellationToken);

    /// <summary>The handler threw: the next attempt, or <c>FAILED</c> at the ceiling. The row's status after; null when it is gone.</summary>
    public Task<string?> FailedAsync(Guid entryId, DateTimeOffset now, string error, CancellationToken cancellationToken) =>
        SettleAsync(
            entryId,
            entry =>
            {
                entry.Failed(now, error, options.Value);
                return entry.Status;
            },
            cancellationToken);

    /// <summary>Retrying cannot help. Terminal, and deliberately not <c>FAILED</c>: the difference is what an operator asks.</summary>
    public Task DeadAsync(Guid entryId, string error, CancellationToken cancellationToken) =>
        SettleAsync(entryId, entry => entry.Stopped(OutboxStatus.Dead, error), cancellationToken);

    private Task SettleAsync(Guid entryId, Action<OutboxEntry> change, CancellationToken cancellationToken) =>
        SettleAsync<object>(
            entryId,
            entry =>
            {
                change(entry);
                return null;
            },
            cancellationToken);

    private async Task<T?> SettleAsync<T>(Guid entryId, Func<OutboxEntry, T?> change, CancellationToken cancellationToken)
        where T : class
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entry = await db.Set<OutboxEntry>()
            .FromSql($"SELECT * FROM outbox WHERE id = {entryId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        var result = entry is null ? null : change(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
