namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the case-health tests meet the recompute's configuration (plan 027 Q7, 025 D32): the thresholds <c>CaseHealthProperties</c> carries in
/// Java. The test calls this member and never B8's options type, which does not exist yet, so B8 binds the body to <c>CaseHealthOptions</c>
/// (section <c>Tcms:CaseHealth</c>, D6) and nothing in a test changes. The services themselves are reached through their interfaces in
/// <c>Tcms.Repository.Health</c>, registered <c>Pending*</c> until B8.
/// </summary>
public static class CaseHealthBinding
{
    /// <summary>The thresholds the host's recompute uses: how old a result may be before it is long-unexecuted, and how long CI may be silent.</summary>
    public static CaseHealthThresholds Thresholds(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        throw new NotImplementedException("B8");
    }
}

/// <summary>The two windows of <c>tcms.case-health</c>: 90 days and 14 days by default.</summary>
public sealed record CaseHealthThresholds(TimeSpan LongUnexecuted, TimeSpan StaleAutomation);
