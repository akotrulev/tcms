using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Case A, B and C of Banking's Payments suite, and one case of the sibling project.</summary>
public sealed record HistoryCases(Guid CaseA, Guid CaseB, Guid CaseC, Guid MobileCase);

/// <summary>
/// The case timeline (plan 028 Q4). Case A, in order:
/// <code>
///   day -6  R1  v1  default  FAILED
///   day -5  R2  v1  default  FAILED
///   day -4  R3  v1  Safari   PASSED     alternation across a configuration: not flake
///           edited to v2
///   day -3  R4  v2  default  PASSED     alternation across a version: not flake either
///   day -2  R5  v2  default  FAILED     the one real alternation, and where the current streak starts
///   day -1  R6  v2  default  FAILED
/// </code>
/// Case B passes once in a run that is then withdrawn; case C is never recorded; a last run is opened and left alone.
/// </summary>
public sealed class CaseHistoryFlow(ApiClient api, Seed seed, RunProbe probe, CancellationToken cancellationToken)
{
    public async Task<HistoryCases> CasesAsync(PlanWorld world, PlanSuites suites, string lead)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(suites);
        var authoring = new PlanFlow(api, cancellationToken);
        var caseA = await authoring.CaseAsync(lead, world.Banking, suites.Payments, "Refund the whole captured amount");
        var caseB = await authoring.CaseAsync(lead, world.Banking, suites.Payments, "Partial refund rounds correctly");
        var caseC = await authoring.CaseAsync(lead, world.Banking, suites.Payments, "Refund a disputed charge");
        var mobile = await authoring.CaseAsync(lead, world.Mobile, suites.Mobile, "Sign in with a passkey");
        return new HistoryCases(caseA, caseB, caseC, mobile);
    }

    public async Task TimelineAsync(
        PlanWorld world, PlanSuites suites, HistoryCases cases, string lead, string engineer, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(suites);
        ArgumentNullException.ThrowIfNull(cases);
        var results = new ResultFlow(api, probe, cancellationToken);
        var acme = world.Acme;
        var banking = world.Banking;
        var defaultConfiguration = await probe.DefaultConfigurationAsync(acme, banking, cancellationToken);
        var safari = await seed.ConfigurationAsync(acme, banking, "Safari", """{"browser":"Safari"}""", cancellationToken);

        CaseBody Run(string name, Guid configurationId, string? release) =>
            RunBodies.OnCases(name, cases.CaseA, cases.CaseB, cases.CaseC)
                .With("configurationId", configurationId)
                .With("releaseVersion", release);

        async Task ExecuteAsync(string name, Guid configurationId, string release, Guid caseId, string kind, int daysAgo)
        {
            var run = await results.RunAsync(lead, banking, Run(name, configurationId, release));
            await results.RecordAsync(engineer, acme, banking, run, caseId, kind);
            await seed.RunExecutedAtAsync(acme, run, now.AddDays(-daysAgo), cancellationToken);
        }

        await ExecuteAsync("Nightly 1", defaultConfiguration, "4.2", cases.CaseA, "FAILED", 6);
        await ExecuteAsync("Nightly 2", defaultConfiguration, "4.2", cases.CaseA, "FAILED", 5);
        await ExecuteAsync("Safari sweep", safari, "4.2", cases.CaseA, "PASSED", 4);

        var edited = await api.Cases(lead).UpdateJsonAsync(
            banking,
            cases.CaseA,
            CaseBody.NewCase("Refund the whole captured amount, including tax", suites.Payments).With("changeComment", "Cover tax"),
            null,
            HttpStatusCode.OK,
            cancellationToken);
        Assert.That(edited.CurrentVersionNo, Is.EqualTo(2), "the fixture needs a genuine second version");
        // The version rows are written now, while the verdicts are in the past: moved so the edit falls between day 4 and day 3.
        await seed.CaseVersionCreatedAtAsync(acme, cases.CaseA, 1, now.AddHours(-168), cancellationToken);
        await seed.CaseVersionCreatedAtAsync(acme, cases.CaseA, 2, now.AddHours(-84), cancellationToken);

        await ExecuteAsync("Nightly 3", defaultConfiguration, "4.3", cases.CaseA, "PASSED", 3);
        await ExecuteAsync("Nightly 4", defaultConfiguration, "4.3", cases.CaseA, "FAILED", 2);
        await ExecuteAsync("Nightly 5", defaultConfiguration, "4.3", cases.CaseA, "FAILED", 1);

        var withdrawn = await results.RunAsync(lead, banking, Run("Withdrawn run", defaultConfiguration, "4.3"));
        await results.RecordAsync(engineer, acme, banking, withdrawn, cases.CaseB, "PASSED");
        await seed.RunExecutedAtAsync(acme, withdrawn, now.AddDays(-1), cancellationToken);
        await seed.SoftDeleteRunAsync(acme, withdrawn, cancellationToken);

        await results.RunAsync(lead, banking, Run("Opened, not started", defaultConfiguration, null));
    }
}
