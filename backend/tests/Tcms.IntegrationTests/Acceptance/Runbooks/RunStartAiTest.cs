using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The base of AC17's tests (plan 045): plan 044's <see cref="PackWriteTest"/>, so a host with AI on and Alpha's <c>Main</c> stack. TD2's
/// <c>Nora</c> is <c>Milo</c> here, a Member of Alpha; <c>Bo</c> is another Member and <c>Mara</c> a Manager.
/// </summary>
public abstract class RunStartAiTest : PackWriteTest
{
    protected async Task<RunStartClient> RunsAsync(Guid userId) => new(Ai, await SessionAsync(userId));

    protected RunStartClient RunsWith(string token) => new(Ai, token);

    /// <summary>One Done task of <c>Payments</c> cut with its sheet entry, and the runbook test <c>Refund above the limit</c>.</summary>
    protected async Task<RunbookTest> RunStartCutWithTestAsync()
    {
        var key = await PackWriteDoneAsync("Refund a card payment", Payments);
        await PackWriteCutAsync(Release);
        await new PackEntryClient(Ai, await SessionAsync(World.Mara))
            .SaveAsync(Release, key, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);
        var manager = await RunsAsync(World.Mara);
        return await manager.AddTestAsync(
            World.Alpha, Payments, RunStartBodies.Test("Refund above the limit", "Refund 512.00 EUR."), Cancellation);
    }

    protected Task<RunbookRun> RunStartAsync(RunStartClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.StartAsync(Release, RunStartBodies.Start(Payments, 1), Cancellation);
    }
}
