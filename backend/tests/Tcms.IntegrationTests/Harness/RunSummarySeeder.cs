namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>RunSummaryReportTest</c>: a run of five cases with four verdicts (two passed by Alice in Billing,
/// one failed by Bob and one blocked by nobody in Checkout), a run nobody executed, and a sibling company's run. The
/// membership names differ from the accounts' own, so a report reaching for the wrong one is visible.
/// </summary>
public sealed class RunSummarySeeder(Seed seed)
{
    private static readonly DateTimeOffset Base = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<RunSummaryWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("RSAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("RSUM", cancellationToken);
        var alice = await MemberAsync(acme.Company, "alice", "Alice Canonical", "Alice Tester", cancellationToken);
        var bob = await MemberAsync(acme.Company, "bob", "Bob Canonical", "Bob Tester", cancellationToken);
        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);
        var checkout = await reporting.SuiteAsync(acme, 2, "Checkout", cancellationToken);

        var passedOne = await reporting.CaseAsync(acme, 1, billing, cancellationToken);
        var passedTwo = await reporting.CaseAsync(acme, 2, billing, cancellationToken);
        var failed = await reporting.CaseAsync(acme, 3, checkout, cancellationToken);
        var blocked = await reporting.CaseAsync(acme, 4, checkout, cancellationToken);
        var unrecorded = await reporting.CaseAsync(acme, 5, checkout, cancellationToken);
        var run = await reporting.RunAsync(acme, 1, null, cancellationToken);
        var emptyRun = await reporting.RunAsync(acme, 2, null, cancellationToken);

        ResultRow[] results =
        [
            new(run, passedOne, "Passed", Base) { ExecutedBy = alice, DurationMs = 1_000 },
            new(run, passedTwo, "Passed", Base.AddSeconds(60)) { ExecutedBy = alice, DurationMs = 2_000 },
            new(run, failed, "Failed", Base.AddSeconds(120)) { ExecutedBy = bob, DurationMs = 500 },
            new(run, blocked, "Blocked", Base.AddSeconds(180)),
            new(run, unrecorded, null, null),
            new(emptyRun, passedOne, null, null),
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(
            umbra, new ResultRow(umbraRun, foreign, "Passed", Base) { DurationMs = 900 }, cancellationToken);

        return new RunSummaryWorld
        {
            Acme = acme,
            Umbra = umbra,
            Alice = alice,
            Run = run,
            EmptyRun = emptyRun,
            UmbraRun = umbraRun,
            Checkout = checkout,
            PassedOne = passedOne,
            PassedTwo = passedTwo,
            Failed = failed,
            Blocked = blocked,
            Unrecorded = unrecorded,
        };
    }

    /// <summary>TC-6, filed in no suite, failed by Alice in the run.</summary>
    public async Task AddUnfiledFailureAsync(RunSummaryWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var unfiled = await reporting.CaseAsync(world.Acme, 6, null, cancellationToken);
        await reporting.ResultAsync(
            world.Acme,
            new ResultRow(world.Run, unfiled, "Failed", Base.AddSeconds(240)) { ExecutedBy = world.Alice, DurationMs = 300 },
            cancellationToken);
    }

    // app_user.email is instance-wide, so it carries the company.
    private async Task<Guid> MemberAsync(
        Guid companyId, string login, string canonicalName, string displayName, CancellationToken cancellationToken)
    {
        var user = await seed.AccountAsync($"{login}@{companyId:N}.test", canonicalName, null, cancellationToken);
        await seed.MembershipAsync(companyId, user, displayName, MembershipState.Active, cancellationToken);
        return user;
    }
}
