using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Records an <c>integration.tracker_issue_created</c> occurrence the way its producer (plan 029) will leave it, and hands it
/// to the target's own dispatcher (plan 028 Q3): one pass in the company's scope on the .NET host, whose loop does not tick
/// on a fake clock; the next tick of <c>tcms.outbox.interval</c> (a minute) on compose's Java. Returns the status each row
/// settled on and asserts nothing, so a test says first what it asked of the API.
/// </summary>
public sealed class TrackerEventDelivery(Seed seed, RunProbe probe)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    public async Task<IReadOnlyList<string>> DeliverAsync(
        Guid companyId, IReadOnlyList<CaseBody> payloads, DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payloads);
        var ids = new List<Guid>(payloads.Count);
        foreach (var payload in payloads)
        {
            ids.Add(await seed.OutboxEventAsync(
                companyId, new OutboxEvent("tracker_issue", TrackerIssueEvents.Type, payload.ToJson(), dueAt), cancellationToken));
        }

        if (SuiteSetup.Current.App is { } app)
        {
            await using var scope = app.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
            await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, cancellationToken);
            return await StatusesAsync(companyId, ids, cancellationToken);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        using var tick = new PeriodicTimer(Poll);
        var statuses = await StatusesAsync(companyId, ids, cancellationToken);
        while (statuses.Contains("PENDING") && await tick.WaitForNextTickAsync(deadline.Token))
        {
            statuses = await StatusesAsync(companyId, ids, cancellationToken);
        }

        return statuses;
    }

    private async Task<IReadOnlyList<string>> StatusesAsync(Guid companyId, IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        (await probe.OutboxAsync(companyId, cancellationToken)).Where(row => ids.Contains(row.Id)).Select(row => row.Status).ToList();
}
