using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The base of Q4's tests: plan 039's <see cref="AssistTest"/> (a host with AI on, projects Alpha and Beta, <c>Milo</c> a Member
/// of Alpha and <c>Bo</c> of both), with issues filed through the API. The model is played by the claim's credential; no vendor
/// is called and the outbox is never delivered.
/// </summary>
public abstract class SuggestRequestTest : AssistTest
{
    protected const string SuggestKind = "case.suggest";

    protected SuggestRequestClient SuggestRequestsAs(string token) => new(Ai, token);

    /// <summary>A Task <paramref name="author"/> files in <paramref name="projectId"/>; its key.</summary>
    protected async Task<string> SuggestRequestFileAsync(Guid projectId, Guid author, string title)
    {
        var issues = Ai.Issues(await SessionAsync(author));
        var typeId = await issues.TypeIdAsync(projectId, "Task", Cancellation);
        var body = IssueBodies.New(projectId, typeId, title).With("description", $"{title}: what a customer sees.");
        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    /// <summary>The approved case <c>TC-1</c> of Alpha.</summary>
    protected Task<Guid> SuggestRequestCaseAsync() =>
        Seed.CaseAsync(
            World.Company,
            World.Alpha,
            new CaseRow("TC-1", 1, "Refund a card payment in full") { Lifecycle = "APPROVED" },
            Cancellation);

    /// <summary><paramref name="userId"/>'s page claims Alpha's job, expecting <c>200</c>.</summary>
    protected async Task<AiJobRun> SuggestRequestClaimAsync(Guid userId, Guid jobId)
    {
        var response = await Ai.AiJobs(await SessionAsync(userId)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(response, HttpStatusCode.OK);
        return ApiClient.Deserialize<AiJobRun>(response);
    }

    /// <summary>Acme's suggestion jobs, whatever their state, read from the database: the job list is gone with AI off.</summary>
    protected Task<long> SuggestRequestJobCountAsync() =>
        Rows.CountAsync(
            "SELECT count(*) FROM ai_job WHERE company_id = @company AND kind = @kind",
            Cancellation,
            ("company", World.Company),
            ("kind", SuggestKind));

    /// <summary>The issue's id, which no response carries.</summary>
    protected async Task<Guid> SuggestRequestIssueIdAsync(string key)
    {
        var rows = await Rows.RowsAsync(
            "SELECT id FROM issue WHERE company_id = @company AND issue_key = @key",
            Cancellation,
            ("company", World.Company),
            ("key", key));
        return (Guid)rows.Single()["id"]!;
    }
}
