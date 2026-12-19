using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The suite history fixture's suites and cases: <c>Payments</c> files one case and claims <c>Refunds</c>' one; <c>Login</c> stands
/// beside it, unclaimed; <c>Reporting</c> is empty; <c>Mobile</c> is the sibling project's.
/// </summary>
public sealed record HistorySuites(
    Guid Payments,
    Guid Refunds,
    Guid Login,
    Guid Empty,
    Guid Mobile,
    Guid PaymentsCase,
    Guid RefundsCase,
    Guid LoginCase);

/// <summary>
/// The suites, cases and claim are written through the real endpoints, so each suite's version marks are the product's own
/// (plan 028 Q4). The runs:
/// <code>
///   day -3  R1  every case    payments PASSED, refunds PASSED, login FAILED
///   day -2  R2  every case    payments FAILED, refunds nothing recorded
///           a later composition of Payments, 36 hours ago
///   day -1  R3  every case    all PASSED
///           R4  every case    nothing recorded at all
///   day -1  R5  refunds only  PASSED, then withdrawn
/// </code>
/// </summary>
public sealed class SuiteHistoryFlow(ApiClient api, Seed seed, RunProbe probe, CancellationToken cancellationToken)
{
    public async Task<HistorySuites> SuitesAsync(PlanWorld world, string lead)
    {
        ArgumentNullException.ThrowIfNull(world);
        var suites = api.Suites(lead);
        async Task<Guid> SuiteAsync(Guid projectId, string name) =>
            (await suites.CreateAsync(projectId, SuiteInputs.Named(name), null, HttpStatusCode.Created, cancellationToken)).Id;

        var payments = await SuiteAsync(world.Banking, "Payments");
        var refunds = await SuiteAsync(world.Banking, "Refunds");
        var login = await SuiteAsync(world.Banking, "Login");
        var empty = await SuiteAsync(world.Banking, "Reporting");
        var mobile = await SuiteAsync(world.Mobile, "Mobile");

        var authoring = new PlanFlow(api, cancellationToken);
        var paymentsCase = await authoring.CaseAsync(lead, world.Banking, payments, "Capture a payment");
        var refundsCase = await authoring.CaseAsync(lead, world.Banking, refunds, "Refund the whole captured amount");
        var loginCase = await authoring.CaseAsync(lead, world.Banking, login, "Sign in with a password");
        await suites.UpdateAsync(
            world.Banking, payments, SuiteInputs.Claiming("Payments", refundsCase), null, HttpStatusCode.OK, cancellationToken);

        return new HistorySuites(payments, refunds, login, empty, mobile, paymentsCase, refundsCase, loginCase);
    }

    /// <summary>Returns each run's id by its name.</summary>
    public async Task<IReadOnlyDictionary<string, Guid>> TimelineAsync(
        PlanWorld world, HistorySuites suites, string lead, string engineer, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(suites);
        var results = new ResultFlow(api, probe, cancellationToken);
        var acme = world.Acme;
        var banking = world.Banking;
        var configuration = await probe.DefaultConfigurationAsync(acme, banking, cancellationToken);
        var runs = new Dictionary<string, Guid>(StringComparer.Ordinal);

        async Task<Guid> RunAsync(string name, string? release, params Guid[] caseIds)
        {
            var body = RunBodies.OnCases(name, caseIds)
                .With("configurationId", configuration)
                .With("releaseVersion", release);
            var id = await results.RunAsync(lead, banking, body);
            runs.Add(name, id);
            return id;
        }

        Task RecordAsync(Guid run, Guid caseId, string kind) => results.RecordAsync(engineer, acme, banking, run, caseId, kind);

        // A run with nothing recorded is timed by its own start, so that moves with the verdicts.
        async Task MoveAsync(Guid run, int daysAgo)
        {
            await seed.RunExecutedAtAsync(acme, run, now.AddDays(-daysAgo), cancellationToken);
            await seed.RunCreatedAtAsync(acme, run, now.AddDays(-daysAgo), cancellationToken);
        }

        // Every version, not v1 alone: each create and claim advanced a composition, and one left stamped "now" would put every
        // run back on v1.
        foreach (var suite in new[] { suites.Payments, suites.Refunds, suites.Login, suites.Empty })
        {
            await seed.SuiteVersionsCreatedAtAsync(acme, suite, now.AddHours(-96), cancellationToken);
        }

        Guid[] everyCase = [suites.PaymentsCase, suites.RefundsCase, suites.LoginCase];
        var first = await RunAsync("Nightly 1", "4.2", everyCase);
        await RecordAsync(first, suites.PaymentsCase, "PASSED");
        await RecordAsync(first, suites.RefundsCase, "PASSED");
        await RecordAsync(first, suites.LoginCase, "FAILED");
        await MoveAsync(first, 3);

        var second = await RunAsync("Nightly 2", "4.2", everyCase);
        await RecordAsync(second, suites.PaymentsCase, "FAILED");
        await MoveAsync(second, 2);

        // A case no run covers: the composition changes without changing what any entry counts.
        await new PlanFlow(api, cancellationToken).CaseAsync(lead, banking, suites.Payments, "Void an authorization");
        await seed.NewestSuiteVersionCreatedAtAsync(acme, suites.Payments, now.AddHours(-36), cancellationToken);

        var third = await RunAsync("Nightly 3", "4.3", everyCase);
        await RecordAsync(third, suites.PaymentsCase, "PASSED");
        await RecordAsync(third, suites.RefundsCase, "PASSED");
        await RecordAsync(third, suites.LoginCase, "PASSED");
        await MoveAsync(third, 1);

        await RunAsync("Opened, not started", null, everyCase);

        var withdrawn = await RunAsync("Withdrawn run", "4.3", suites.RefundsCase);
        await RecordAsync(withdrawn, suites.RefundsCase, "PASSED");
        await MoveAsync(withdrawn, 1);
        await seed.SoftDeleteRunAsync(acme, withdrawn, cancellationToken);

        return runs;
    }
}
