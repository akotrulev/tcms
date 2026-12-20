using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What every nested fixture of <see cref="IngestionEndpointTests"/> stands on: <see cref="IngestionSeeder"/>'s fresh company and the
/// sessions of its people. Reports are posted with the CI account's API token, which is who calls this endpoint.
/// </summary>
public abstract class IngestionFixture : ApiTest
{
    protected IngestionWorld World { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Member { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string RobotSession { get; private set; } = string.Empty;

    /// <summary>The CI job: the token's secret as the bearer.</summary>
    protected IngestionClient Ci => Api.Ingestions(World.Ci.Secret);

    [SetUp]
    public async Task SeedTheProject()
    {
        World = await new IngestionSeeder(Seed, Ids).SeedAsync(Api, IssuedSessionAsync, Cancellation);
        Lead = await IssuedSessionAsync(World.Lead, World.Company);
        Member = await IssuedSessionAsync(World.Member, World.Company);
        NoGrant = await IssuedSessionAsync(World.NoGrant, World.Company);
        RobotSession = await IssuedSessionAsync(World.Robot, World.Company);
    }

    /// <summary>The CI job posts <paramref name="report"/> and is answered <c>201</c>.</summary>
    protected Task<IngestionJob> PostedAsync(string report, string idempotencyKey) =>
        Ci.IngestAsync(World.Banking, IngestionBodies.Junit(report), idempotencyKey, HttpStatusCode.Created, Cancellation);

    protected Task<RestResponse> PostAsync(string report, string? idempotencyKey) =>
        Ci.IngestRawAsync(World.Banking, IngestionBodies.Junit(report), idempotencyKey, Cancellation);

    protected Task<RestResponse> DownloadAsync(string token, Guid jobId) =>
        Api.Ingestions(token).ReportRawAsync(World.Banking, jobId, Cancellation);

    protected Task<AutomationMapping> ConfirmedAsync(string testName, Guid caseId) =>
        Api.AutomationMappings(Lead).ConfirmAsync(World.Banking, IngestionBodies.Mapping(testName, caseId), Cancellation);

    /// <summary>A report of the one test the keyed case is bound to, passing.</summary>
    protected static string KeyedPass() => JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"));

    /// <summary>A report of one test no case answers to.</summary>
    protected static string Unmatchable() => JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.GhostTest", "unknown"));
}
