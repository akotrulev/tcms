using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// The base of Q3's tests (plan 048): plan 039's <see cref="AssistTest"/> (a host with AI on, Acme's Alpha) with the stacks
/// <c>Backend</c> and <c>Frontend</c>, an epic, under it TD2's story with two criteria (the first ticked), a comment and
/// one sub-task, and a second story. <c>Milo</c> asks. No model is called: the asker claims the job, and the run's reads and writes are made
/// with the credential that claim hands out.
/// </summary>
public abstract class RequestTest : AssistTest
{
    protected const string JobKind = "story.refine";

    private Guid backend;

    protected string Epic { get; private set; } = string.Empty;

    protected string Story { get; private set; } = string.Empty;

    protected string SubTask { get; private set; } = string.Empty;

    protected string OtherStory { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheRefinableStoryAsync()
    {
        var session = await SessionAsync(World.Mara);
        var stacks = Ai.Stacks(session);
        backend = (await stacks.ListAsync(World.Alpha, false, Cancellation)).Single().Id;
        await stacks.UpdateAsync(backend, new CaseBody().With("name", "Backend"), HttpStatusCode.OK, Cancellation);
        await stacks.CreateAsync(
            World.Alpha,
            new CaseBody().With("name", "Frontend").With("firstVersion", "1.0.0"),
            null,
            HttpStatusCode.Created,
            Cancellation);

        Epic = await RequestIssueAsync("Epic", "Supplier payments");
        Story = await RequestIssueAsync(
            "Story",
            "Import supplier invoices",
            body => body
                .With("parentKey", Epic)
                .With("assigneeId", World.Milo)
                .With("description", "Finance uploads a CSV of supplier invoices and each row becomes an invoice.")
                .With(
                    "acceptanceCriteria",
                    new[] { "A CSV upload creates one invoice per row", "A row with no amount is reported" }));
        await Ai.Issues(session).UpdateAsync(
            Story,
            new CaseBody().With(
                "acceptanceCriteria",
                new[]
                {
                    new CaseBody().With("text", "A CSV upload creates one invoice per row").With("done", true),
                    new CaseBody().With("text", "A row with no amount is reported").With("done", false),
                }),
            Cancellation);
        await RequestMoveAsync(Story, "Refining");
        SubTask = await RequestIssueAsync(
            "Sub-task", "Add the import endpoint", body => body.With("parentKey", Story).With("stackId", backend));
        OtherStory = await RequestIssueAsync("Story", "Export invoices to accounting", body => body.With("parentKey", Epic));
        await Ai.Issues(await SessionAsync(World.Milo)).CommentAsync(Story, "Amounts are always in euros.", Cancellation);
    }

    // ---- who calls ----

    protected async Task<RequestClient> RequesterAsync(Guid userId) => new(Ai, await SessionAsync(userId));

    // ---- the request and its jobs ----

    protected async Task<RestResponse> RequestRawAsync(Guid userId, string key, string? note = null) =>
        await (await RequesterAsync(userId)).AskRawAsync(key, RequestBodies.Ask(note), Cancellation);

    /// <summary>A request that is taken: <c>202</c>, and the job's id.</summary>
    protected async Task<Guid> RequestJobAsync(Guid userId, string key, string? note = null)
    {
        var response = await RequestRawAsync(userId, key, note);
        Expect(response, HttpStatusCode.Accepted);
        return ApiClient.Deserialize<RefinementRequest>(response).JobId;
    }

    protected Task<Guid> RequestIssueIdAsync(string key) =>
        new TrackerProbe(Suite.OwnerConnectionString).IssueIdAsync(World.Company, key, Cancellation);

    /// <summary>The issue's refinement jobs as <c>listAiJobs</c> lists them to the Member.</summary>
    protected async Task<IReadOnlyList<AiJob>> RequestJobsAsync(string key)
    {
        var issueId = await RequestIssueIdAsync(key);
        var page = await Ai.AiJobs(await SessionAsync(World.Milo))
            .ListAsync(World.Alpha, Cancellation, ("kind", JobKind), ("subjectId", issueId.ToString("D")));
        return page.Items;
    }

    /// <summary>Every refinement job the database holds, whatever its project or company.</summary>
    protected Task<long> RequestJobCountAsync() =>
        Rows.CountAsync("SELECT count(*) FROM ai_job WHERE kind = @kind", Cancellation, ("kind", JobKind));

    /// <summary>
    /// The server agent's claim, with every job of another kind dropped first: filing an issue in a project with a server
    /// agent queues a sorting run.
    /// </summary>
    protected async Task<RestResponse> RequestGatewayClaimAsync()
    {
        await Rows.ExecuteAsync("DELETE FROM ai_job WHERE kind <> @kind", Cancellation, ("kind", JobKind));
        return await GatewayClaimRawAsync();
    }

    // ---- the run ----

    /// <summary>The person claims the job in Alpha (<c>claimAiJob</c>); the run it hands out.</summary>
    protected async Task<AiJobRun> RequestClaimAsync(Guid userId, Guid jobId)
    {
        var claim = await Ai.AiJobs(await SessionAsync(userId)).ClaimRawAsync(World.Alpha, jobId, Cancellation);
        Expect(claim, HttpStatusCode.OK);
        return ApiClient.Deserialize<AiJobRun>(claim);
    }

    /// <summary>The calls the run's tools make, with the run's own credential.</summary>
    protected RequestClient RunOf(AiJobRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new RequestClient(Ai, run.Credential.Token);
    }

    protected async Task RequestEndAsync(AiJobRun run, string outcome, string? summary = null, string? errorCode = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        var body = Result(outcome, errorCode: errorCode);
        await ReportAsync(run.LeaseId, summary is null ? body : body.With("summary", summary));
    }

    protected static JsonElement RequestInput(AiJobRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return JsonSerializer.SerializeToElement(run.Input);
    }

    /// <summary>The note the run was handed; null when it has none.</summary>
    protected static string? RequestNote(AiJobRun run) =>
        RequestInput(run).TryGetProperty("note", out var note) ? note.GetString() : null;

    // ---- issues ----

    /// <summary>Files an issue in Alpha as the Manager; its key.</summary>
    protected async Task<string> RequestIssueAsync(string typeName, string title, Func<CaseBody, CaseBody>? more = null)
    {
        var issues = Ai.Issues(await SessionAsync(World.Mara));
        var body = IssueBodies.New(World.Alpha, await issues.TypeIdAsync(World.Alpha, typeName, Cancellation), title);
        return (await issues.CreateAsync(more?.Invoke(body) ?? body, Cancellation)).Key;
    }

    /// <summary>What a proposal job must not change about an issue, as one text.</summary>
    protected async Task<string> RequestIssueAsItIsAsync(string key)
    {
        var issue = await Ai.Issues(await SessionAsync(World.Mara)).GetAsync(key, Cancellation);
        var criteria = (issue.AcceptanceCriteria ?? [])
            .OrderBy(criterion => criterion.Position)
            .Select(criterion => $"{(criterion.Done ? "[x]" : "[ ]")} {criterion.Text}");
        string[] members =
        [
            issue.Title,
            issue.Description ?? "-",
            issue.Status.Name,
            issue.Assignee?.Id.ToString("D") ?? "-",
            issue.StackId?.ToString("D") ?? "-",
            issue.Release?.Id.ToString("D") ?? "-",
            .. criteria,
        ];
        return string.Join('\n', members);
    }

    protected async Task<IReadOnlyList<string>> RequestIssueKeysAsync() =>
        (await Ai.Issues(await SessionAsync(World.Mara)).ListAsync(World.Alpha, Cancellation)).Select(issue => issue.Key).ToList();

    /// <summary>A page of Alpha whose one block holds <paramref name="text"/>, linked to the issue; the page's id.</summary>
    protected async Task<Guid> RequestLinkedPageAsync(string key, string text)
    {
        var pages = Ai.DocPages(await SessionAsync(World.Mara));
        var page = await pages.CreateAsync(World.Alpha, "Invoice CSV format", [text], Cancellation);
        var linked = await pages.LinkRawAsync(
            World.Alpha,
            page.Id,
            page.Blocks[0].Id,
            new CaseBody().With("sourceType", "ISSUE").With("sourceId", await RequestIssueIdAsync(key)),
            Cancellation);
        Expect(linked, HttpStatusCode.Created);
        await new TrackerProjections(Suite.App).RefreshDocLinksAsync(World.Company, Cancellation);
        return page.Id;
    }

    // ---- what an issue can be when it may not be asked about ----

    /// <summary>Puts the story, its sub-task or a new bug into the named state and answers the key of the subject.</summary>
    protected async Task<string> RequestSubjectAsync(string subject)
    {
        switch (subject)
        {
            case "done story":
                await RequestMoveAsync(Story, "Done");
                return Story;
            case "story in a cut release":
                await RequestFreezeAsync(Story);
                return Story;
            case "done story in a cut release":
                await RequestFreezeAsync(Story);
                await RequestMoveAsync(Story, "Done");
                return Story;
            case "story in a closed release":
                await RequestCloseReleaseAroundAsync(Story);
                return Story;
            case "sub-task":
                return SubTask;
            case "done sub-task":
                await RequestMoveAsync(SubTask, "Done");
                return SubTask;
            case "bug":
                return await RequestIssueAsync("Bug", "Rounding is off");
            default:
                throw new ArgumentOutOfRangeException(nameof(subject), subject, "No such subject.");
        }
    }

    protected static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        Expect(response, status);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    private async Task RequestMoveAsync(string key, string statusName)
    {
        var session = await SessionAsync(World.Mara);
        var workflow = await Ai.Workflows(session).GetAsync(World.Alpha, Cancellation);
        await Ai.Issues(session).TransitionAsync(
            key, workflow.Statuses.Single(status => status.Name == statusName).Id, Cancellation);
    }

    /// <summary>TD2's E-FROZEN: given <c>Backend</c>, finished, cut, then recorded Failed, so it is not done inside a cut release.</summary>
    private async Task RequestFreezeAsync(string key)
    {
        var release = await RequestCutWithAsync(key);
        await new VerdictClient(Ai, await SessionAsync(World.Milo))
            .RecordAsync(release, key, VerdictBodies.Failed("rounding off"), Cancellation);
    }

    /// <summary>A passed story's release is taken to production and closed; the story is then moved back by hand.</summary>
    private async Task RequestCloseReleaseAroundAsync(string key)
    {
        var release = await RequestCutWithAsync(key);
        await new VerdictClient(Ai, await SessionAsync(World.Milo))
            .RecordAsync(release, key, VerdictBodies.Passed(), Cancellation);
        var steps = new StepClient(Ai, await SessionAsync(World.Mara));
        await steps.MarkAsync(release, StepBodies.Step([]), Cancellation);
        await steps.SmokeAsync(release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(release, StepBodies.Step([]), Cancellation);
        await RequestMoveAsync(key, "Refining");
    }

    private async Task<Guid> RequestCutWithAsync(string key)
    {
        var session = await SessionAsync(World.Mara);
        var issues = Ai.Issues(session);
        await issues.UpdateAsync(key, new CaseBody().With("stackId", backend), Cancellation);
        await issues.IncludeAsync(key, Cancellation);
        var stacks = await Ai.Stacks(session).ListAsync(World.Alpha, false, Cancellation);
        var release = stacks.Single(stack => stack.Id == backend).OpenRelease!.Id;
        var cuts = new CutClient(Ai, session);
        var preview = await cuts.PreviewAsync(release, Cancellation);
        await cuts.CutAsync(
            release,
            CutBodies.Of(preview.Contents.Issues.Select(issue => issue.Key).ToArray(), [], null, null),
            Cancellation);
        return release;
    }
}
