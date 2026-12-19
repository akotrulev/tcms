using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Waits, on a condition, for the target to deliver an outbox event (plan 027 Q6). The Java tests ran the dispatcher by hand inside their own process; a
/// <c>BothBackends</c> test cannot, so it waits for the target's own dispatcher to settle the row — on compose's Java that is one tick of
/// <c>tcms.outbox.interval</c> (one minute). The .NET host's loop never ticks on its fake clock, so there each poll first runs one pass in
/// the company's scope, as <see cref="TrackerEventDelivery"/> does (plan 029 D17). The wait ends the moment every row of the type is <c>SENT</c> and fails, naming what it saw last, at the deadline.
/// </summary>
public sealed class OutboxDelivery(CaseWriteProbe probe)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    /// <summary>Returns once <paramref name="companyId"/> holds exactly <paramref name="rows"/> rows of <paramref name="eventType"/> and every one is <c>SENT</c>.</summary>
    public async Task AwaitSentAsync(Guid companyId, string eventType, int rows, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        using var tick = new PeriodicTimer(Poll);
        IReadOnlyList<string> statuses = [];
        try
        {
            do
            {
                if (SuiteSetup.Current.App is { } app)
                {
                    await using var scope = app.Services.CreateAsyncScope();
                    scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
                    await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, deadline.Token);
                }

                statuses = await probe.OutboxStatusesAsync(companyId, eventType, deadline.Token);
                if (statuses.Count == rows && statuses.All(status => status == "SENT"))
                {
                    return;
                }
            }
            while (await tick.WaitForNextTickAsync(deadline.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AssertionException(
                $"{eventType} was not delivered within {Deadline}: wanted {rows} SENT row(s), last read [{string.Join(", ", statuses)}] for company {companyId}");
        }
    }
}
