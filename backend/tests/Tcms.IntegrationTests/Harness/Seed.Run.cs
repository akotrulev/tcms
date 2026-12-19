namespace Tcms.IntegrationTests.Harness;

/// <summary>What no run endpoint can write any more (plan 028 Q2).</summary>
public sealed partial class Seed
{
    /// <summary>Erases the request a run recorded, which is what a run created before the column carries: every create fills it.</summary>
    public Task ClearRunScopeAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET scope_request = NULL WHERE id = @run",
            cancellationToken,
            ("run", runId));
}
