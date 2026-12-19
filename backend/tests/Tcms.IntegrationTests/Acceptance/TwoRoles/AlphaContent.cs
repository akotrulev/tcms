using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// The things in Alpha a test acts on. Cases are created through <c>POST /cases</c>, whose key (<c>case:create</c>) the
/// plan keeps, so a case has a real version; everything else is written past the API.
/// </summary>
public sealed class AlphaContent(Seed seed, ApiClient api, TwoRolesWorld world, CancellationToken cancellationToken)
{
    public Task<Guid> SuiteAsync(string name = "Checkout") =>
        seed.SuiteAsync(world.Company, world.Alpha, new SuiteRow("SU-501", 501, name, "DRAFT"), cancellationToken);

    public Task<TestCase> CaseAsync(Guid suite, string title = "Refund over limit is refused") =>
        api.Cases(world.Mara.Session).CreateJsonAsync(
            world.Alpha, CaseBody.NewCase(title, suite), null, HttpStatusCode.Created, cancellationToken);

    public Task<Guid> PlanAsync() =>
        seed.PlanAsync(world.Company, world.Alpha, new PlanRow("PL-501", 501, "Release plan"), cancellationToken);

    public async Task<string> IssueAsync(int number, string title)
    {
        var key = $"ALPHA-{number}";
        await seed.IssueRowAsync(world.Company, world.Alpha, key, number, "Task", title, null, cancellationToken);
        return key;
    }

    /// <summary>A key time can be logged against: the time module reads its own projection of an issue.</summary>
    public async Task<string> TimedIssueAsync(int number)
    {
        var key = $"ALPHA-{number}";
        await seed.TimeIssueFactAsync(world.Company, world.Alpha, new TimeIssueRow(key, "Time goes here"), cancellationToken);
        return key;
    }

    public Task<Guid> ArtifactAsync() => seed.ArtifactAsync(world.Company, world.Alpha, "Audit evidence", cancellationToken);

    public async Task<Guid> DraftPageAsync()
    {
        var page = await seed.PublishedPageAsync(
            world.Company, world.Alpha, new PageRow("DOC-501", 501, "refund_policy", "Refund policy"), cancellationToken);
        await seed.PageStandingAsync(world.Company, page, "DRAFT", 1, cancellationToken);
        return page;
    }

    public Task<Guid> ReleaseAsync() =>
        seed.DatedReleaseAsync(world.Company, world.Alpha, "2.4.0", DateTimeOffset.UnixEpoch.AddDays(20000), cancellationToken);

    public Task ReviewOnAsync(bool authorMayApproveOwnWork) =>
        seed.ReviewSettingsAsync(world.Company, world.Alpha, 0, authorMayApproveOwnWork, cancellationToken);

    public async Task<Guid> SubmittedCaseAsync(Person submitter)
    {
        var testCase = await CaseAsync(await SuiteAsync());
        var response = await api.Cases(submitter.Session).SetStatusRawAsync(
            world.Alpha, testCase.Id, BulkBodies.Status("IN_REVIEW"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{submitter.Name} submits the case: {response.Content}");
        return testCase.Id;
    }

    public async Task<Guid> SubmittedSuiteAsync(Person submitter)
    {
        var suite = await SuiteAsync();
        var response = await api.Suites(submitter.Session).SetStatusRawAsync(world.Alpha, suite, "IN_REVIEW", cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{submitter.Name} submits the suite: {response.Content}");
        return suite;
    }

    public async Task<Guid> SubmittedPlanAsync(Person submitter)
    {
        var plan = await PlanAsync();
        await api.Plans(submitter.Session).SetStatusAsync(
            world.Alpha, plan, new PlanStatusInput(PlanStatusInputStatus.IN_REVIEW), HttpStatusCode.OK, cancellationToken);
        return plan;
    }
}
