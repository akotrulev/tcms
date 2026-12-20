using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Repository.Health;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the case-health tests meet the recompute's configuration (plan 027 Q7, 025 D32): the thresholds <c>CaseHealthProperties</c> carries in
/// Java. The test calls this member, which reads <c>CaseHealthOptions</c>
/// (section <c>Tcms:CaseHealth</c>, plan 027 D6) from the host's own container (bound by B8). The services themselves are reached through their interfaces in
/// <c>Tcms.Repository.Health</c>, real since B8.
/// </summary>
public static class CaseHealthBinding
{
    /// <summary>The thresholds the host's recompute uses: how old a result may be before it is long-unexecuted, and how long CI may be silent.</summary>
    public static CaseHealthThresholds Thresholds(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.GetRequiredService<IOptions<CaseHealthOptions>>().Value;
        return new CaseHealthThresholds(options.LongUnexecuted, options.StaleAutomation);
    }
}

/// <summary>The two windows of <c>tcms.case-health</c>: 90 days and 14 days by default.</summary>
public sealed record CaseHealthThresholds(TimeSpan LongUnexecuted, TimeSpan StaleAutomation);
