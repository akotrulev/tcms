using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Records an <c>integration.tracker_issue_created</c> occurrence the way its producer (plan 029) leaves it, and hands it
/// to the host's dispatcher (plan 028 Q3): one pass in the company's scope, because the loop does not tick on a fake clock.
/// Returns the status each row settled on and asserts nothing, so a test says first what it asked of the API.
/// </summary>
public sealed class TrackerEventDelivery(Seed seed, RunProbe probe)
{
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

        await using var scope = SuiteSetup.Current.App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, cancellationToken);
        return await StatusesAsync(companyId, ids, cancellationToken);
    }

    private async Task<IReadOnlyList<string>> StatusesAsync(Guid companyId, IReadOnlyList<Guid> ids, CancellationToken cancellationToken) =>
        (await probe.OutboxAsync(companyId, cancellationToken)).Where(row => ids.Contains(row.Id)).Select(row => row.Status).ToList();
}
