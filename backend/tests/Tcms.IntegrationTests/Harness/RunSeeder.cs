namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the run and clone classes stand on (plan 028 Q2): <see cref="PlanSeeder"/>'s two companies and their people, a robot
/// holding Automation Service on <c>Banking</c>, the five flat suites — <c>Payments</c> files nothing and claims by the tag rule
/// <c>refunds</c> — and the two Acme projects' default configurations. Fresh companies start their <c>TP-</c>, <c>TR-</c> and
/// <c>TC-</c> counters at 1, which is what the Java fixtures reset between tests.
/// </summary>
public sealed record RunWorld(PlanWorld People, Guid Robot, PlanSuites Suites, Guid DefaultConfiguration, Guid MobileConfiguration);

public sealed class RunSeeder(Seed seed, RunProbe probe)
{
    public async Task<RunWorld> SeedAsync(string projectKeyPrefix, CancellationToken cancellationToken)
    {
        var plans = new PlanSeeder(seed);
        var people = await plans.SeedAsync(projectKeyPrefix, cancellationToken);
        var robot = await seed.ActiveMemberAsync(people.Acme, "rc-robot", "CI", cancellationToken);
        await seed.ProjectGrantAsync(people.Acme, RoleIds.AutomationService, robot, people.Banking, cancellationToken);
        var suites = await plans.SuitesAsync(people, cancellationToken);
        await seed.SuiteTagRuleAsync(people.Acme, suites.Payments, "refunds", cancellationToken);

        return new RunWorld(
            people,
            robot,
            suites,
            await probe.DefaultConfigurationAsync(people.Acme, people.Banking, cancellationToken),
            await probe.DefaultConfigurationAsync(people.Acme, people.Mobile, cancellationToken));
    }
}
