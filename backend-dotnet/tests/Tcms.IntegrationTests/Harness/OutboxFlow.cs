using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives the outbox the way a producer and the job do: each call is one DI scope of <paramref name="host"/> set
/// to one company — the .NET company context (plan 025 §5) — with the event written through that scope's
/// <see cref="TcmsDbContext"/>, so it commits with the producer's work or not at all. Events are about
/// <paramref name="subjectId"/>, a <c>case</c>.
/// </summary>
public sealed class OutboxFlow(TcmsAppFactory host, Guid subjectId)
{
    public const string AggregateType = "case";

    /// <summary>Records and commits an event, as a producer's unit of work does.</summary>
    public Task RecordAsync(Guid companyId, string eventType, string note, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            services.GetRequiredService<IOutbox>().Record(AggregateType, subjectId, eventType, new NotePayload(note));
            await db.SaveChangesAsync(cancellationToken);
        });

    /// <summary>Records an event in a scope that ends without saving — a producer that failed before committing.</summary>
    public Task RecordWithoutCommittingAsync(Guid companyId, string eventType, string note) =>
        InCompanyAsync(companyId, (services, _) =>
        {
            services.GetRequiredService<IOutbox>().Record(AggregateType, subjectId, eventType, new NotePayload(note));
            return Task.CompletedTask;
        });

    /// <summary>Records and saves an event inside a transaction that then rolls back — the producer's work failed after it.</summary>
    public Task RecordAndRollBackAsync(Guid companyId, string eventType, string note, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            services.GetRequiredService<IOutbox>().Record(AggregateType, subjectId, eventType, new NotePayload(note));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.RollbackAsync(cancellationToken);
        });

    /// <summary>Records a coalesced event of <paramref name="eventType"/> and commits.</summary>
    public Task CoalesceAsync(Guid companyId, string eventType, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            await services.GetRequiredService<IOutbox>().RecordCoalescedAsync(eventType, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        });

    /// <summary>One dispatcher pass inside <paramref name="companyId"/>; the number delivered.</summary>
    public async Task<int> DispatchAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var delivered = 0;
        await InCompanyAsync(companyId, async (services, _) =>
            delivered = await OutboxBinding.DispatchDueAsync(services, cancellationToken));
        return delivered;
    }

    /// <summary>A dispatcher pass started while the scope's context holds an open transaction.</summary>
    public Task DispatchInsideATransactionAsync(Guid companyId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await OutboxBinding.DispatchDueAsync(services, cancellationToken);
        });

    /// <summary>The ledger's claim of <paramref name="entryId"/> at <paramref name="now"/>, inside <paramref name="companyId"/>.</summary>
    public async Task<bool> ClaimAsync(Guid companyId, Guid entryId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var claimed = false;
        await InCompanyAsync(companyId, async (services, _) =>
            claimed = await OutboxBinding.ClaimAsync(services, entryId, now, cancellationToken));
        return claimed;
    }

    private async Task InCompanyAsync(Guid companyId, Func<IServiceProvider, TcmsDbContext, Task> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        await work(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<TcmsDbContext>());
    }
}
