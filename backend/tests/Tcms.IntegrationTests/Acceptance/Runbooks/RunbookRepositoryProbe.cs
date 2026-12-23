using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>One read of the test repository: which, what it answered and the body as served.</summary>
public sealed record RunbookRepositoryRead(string Read, HttpStatusCode Status, string Body);

/// <summary>
/// The test repository beside a runbook: the approved case <c>STK-TC-1</c> with its version and one test run holding it, written by SQL,
/// and the case, test-run and report reads over them.
/// </summary>
public sealed class RunbookRepositoryProbe
{
    private readonly ApiClient api;
    private readonly string token;
    private readonly Guid project;
    private readonly Guid testCase;
    private readonly Guid run;

    private RunbookRepositoryProbe(ApiClient api, string token, Guid project, Guid testCase, Guid run)
    {
        this.api = api;
        this.token = token;
        this.project = project;
        this.testCase = testCase;
        this.run = run;
    }

    public static async Task<RunbookRepositoryProbe> SeedAsync(
        Seed seed,
        ApiClient api,
        string token,
        Guid company,
        Guid project,
        DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seed);
        var testCase = await seed.CaseAsync(
            company, project, new CaseRow("STK-TC-1", 1, "Refund a card") { Lifecycle = "APPROVED" }, cancellationToken);
        await seed.CaseVersionAsync(company, testCase, new VersionRow(1, null, null, false, at), cancellationToken);
        var run = await seed.RunAsync(company, project, new RunRow("STK-TR-1", 1), cancellationToken);
        await seed.ExecutionAsync(company, project, run, testCase, cancellationToken);
        return new RunbookRepositoryProbe(api, token, project, testCase, run);
    }

    public async Task<IReadOnlyList<RunbookRepositoryRead>> ReadAsync(CancellationToken cancellationToken) =>
    [
        Answer("cases", await api.Cases(token).ListRawAsync(project, CaseQuery.Empty, cancellationToken)),
        Answer("case", await api.Cases(token).GetRawAsync(project, testCase, cancellationToken)),
        Answer("case versions", await api.Cases(token).VersionsRawAsync(project, testCase, cancellationToken)),
        Answer("test runs", await api.Runs(token).ListRawAsync(project, cancellationToken)),
        Answer("test run", await api.Runs(token).GetRawAsync(project, run, cancellationToken)),
        Answer("dashboard report", await api.Dashboards(token).ReadRawAsync(project, cancellationToken)),
        Answer("report jobs", await api.Reports(token).JobsRawAsync(project, cancellationToken)),
    ];

    private static RunbookRepositoryRead Answer(string read, RestResponse response) =>
        new(read, response.StatusCode, ApiClient.Body(response));
}
