using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// What a media test arranges, through the endpoints wherever one exists: issues, drafts, attached files, comments with a
/// file, assistant and CI credentials, and the cases and executions the older upload paths hang a file on. Every step asserts
/// the answer the test depends on.
/// </summary>
public sealed class MediaFlow(
    ApiClient api, Seed seed, TrackerProbe rows, RunProbe runs, MediaWorld world, CancellationToken cancellationToken)
{
    public MediaWorld World => world;

    /// <summary>A story in Media, filed by <paramref name="token"/>'s bearer.</summary>
    public Task<string> IssueAsync(string token) =>
        Issues(token, world.Company, world.Project).FiledAsync("Story", "Checkout fails on a saved card");

    public Task<string> OtherProjectIssueAsync() =>
        Issues(world.Member.Session, world.Company, world.OtherProject).FiledAsync("Story", "Rotate the signing keys");

    public Task<string> UmbraIssueAsync() =>
        Issues(world.Outsider.Session, world.UmbraCompany, world.UmbraProject).FiledAsync("Story", "Umbra's own checkout");

    public Task<string> EpicAsync() => Issues(world.Member.Session, world.Company, world.Project).FiledAsync("Epic", "Checkout");

    public Task<string> ChildStoryAsync(string parentKey) =>
        Issues(world.Member.Session, world.Company, world.Project).FiledAsync("Story", "Saved cards", parentKey);

    /// <summary>A draft in Media holding the eleven bytes <c>hello world</c>.</summary>
    public Task<Attachment> DraftAsync(string token, string filename = "shot.png", string contentType = "image/png") =>
        api.Uploads(token).DraftAsync(world.Project, filename, contentType, Content(), cancellationToken);

    /// <summary>A draft of <paramref name="token"/>'s bearer in <paramref name="projectId"/>.</summary>
    public Task<Attachment> DraftInAsync(string token, Guid projectId) =>
        api.Uploads(token).DraftAsync(projectId, "shot.png", "image/png", Content(), cancellationToken);

    public async Task<IReadOnlyList<Guid>> DraftsAsync(string token, int count)
    {
        var drafts = new List<Guid>();
        for (var index = 0; index < count; index++)
        {
            drafts.Add((await DraftAsync(token, $"shot-{index}.png")).Id);
        }

        return drafts;
    }

    /// <summary>A file on the issue: uploaded and claimed by <paramref name="token"/>'s bearer, as the issue lists it.</summary>
    public async Task<Attachment> AttachedAsync(
        string token, string key, string filename = "shot.png", string contentType = "image/png")
    {
        var draft = await DraftAsync(token, filename, contentType);
        var issue = await api.IssueFiles(token).AttachAsync(key, [draft.Id], cancellationToken);
        return issue.Attachments.Single(file => file.Id == draft.Id);
    }

    /// <summary>A comment whose body names a new file: the comment's id and the file's.</summary>
    public async Task<(Guid CommentId, Guid FileId)> CommentWithFileAsync(string token, string key, string filename = "note.txt")
    {
        var draft = await DraftAsync(token, filename, "text/plain");
        var comment = await api.Issues(token).CommentAsync(key, $"See {MediaText.Reference(draft)}", cancellationToken);
        return (comment.Id, draft.Id);
    }

    /// <summary>A file claimed onto an issue of Operations, a project <c>Colleague</c> holds no grant on.</summary>
    public async Task<Guid> OtherProjectFileAsync()
    {
        var key = await OtherProjectIssueAsync();
        var draft = await DraftInAsync(world.Member.Session, world.OtherProject);
        await api.IssueFiles(world.Member.Session).AttachAsync(key, [draft.Id], cancellationToken);
        return draft.Id;
    }

    public async Task<Guid> UmbraDraftAsync() => (await DraftInAsync(world.Outsider.Session, world.UmbraProject)).Id;

    public async Task<Guid> UmbraFileAsync()
    {
        var key = await UmbraIssueAsync();
        var fileId = await UmbraDraftAsync();
        await api.IssueFiles(world.Outsider.Session).AttachAsync(key, [fileId], cancellationToken);
        return fileId;
    }

    public async Task DeleteIssueAsync(string key)
    {
        var response = await api.Issues(world.Member.Session).DeleteRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"DELETE /api/v1/issues/{key}: {response.Content}");
    }

    public async Task<string> AssistantAsync(MediaPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);
        var issued = await api.Assistants(person.Session)
            .ConnectAsync(new AssistantInput("media-bot", null), HttpStatusCode.Created, cancellationToken);
        return issued.Secret;
    }

    /// <summary>A CI credential of Media, issued by its Manager.</summary>
    public async Task<string> CiCredentialAsync()
    {
        var issued = await api.CiCredentials(world.Manager.Session)
            .CreateAsync(world.Project, new CiCredentialInput(null, "media-ci"), HttpStatusCode.Created, cancellationToken);
        return issued.Secret;
    }

    /// <summary>Case <c>TC-<paramref name="number"/></c> of <paramref name="projectId"/>, filed in no suite.</summary>
    public Task<Guid> CaseAsync(Guid companyId, Guid projectId, int number) =>
        seed.CaseAsync(companyId, projectId, new CaseRow($"TC-{number}", number, "Play back a recording"), cancellationToken);

    /// <summary>A file of <paramref name="size"/> bytes on a case, which must answer <c>201</c>.</summary>
    public async Task CaseFileAsync(string token, Guid projectId, Guid caseId, long size)
    {
        using var content = new GeneratedFileStream(size);
        var response = await api.Cases(token).AttachStreamRawAsync(projectId, caseId, "recording.bin", content, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"a {size} byte case file: {response.Content}");
    }

    /// <summary>
    /// One execution of a run over a two-step case in Media, with the id of its first step, which has a recorded result: a step
    /// takes evidence only then.
    /// </summary>
    public async Task<(Guid RunId, Guid ExecutionId, Guid StepId)> ExecutionAsync()
    {
        var token = world.Member.Session;
        var suite = await seed.SuiteAsync(world.Company, world.Project, cancellationToken);
        var testCase = await api.Cases(token).CreateJsonAsync(
            world.Project, CaseBody.NewCase("Play back a recording", suite), null, HttpStatusCode.Created, cancellationToken);
        var run = await api.Runs(token).CreateAsync(
            world.Project, RunBodies.OnCases("Recording run", testCase.Id), null, HttpStatusCode.Created, cancellationToken);
        var executions = await new RunFlow(api, seed, cancellationToken).ExecutionsAsync(token, world.Project, run.Id);
        var executionId = executions[0].Id;
        var execution = await api.Runs(token)
            .ExecutionAsync(world.Project, run.Id, executionId, HttpStatusCode.OK, cancellationToken);
        var stepId = execution.Steps[0].StepId;
        var passed = await runs.StatusIdAsync(world.Company, world.Project, "PASSED", cancellationToken);
        await api.Runs(token).RecordAsync(
            world.Project,
            run.Id,
            executionId,
            ResultBodies.WithSteps(passed, ResultBodies.Step(stepId, passed)),
            "0",
            HttpStatusCode.OK,
            cancellationToken);
        return (run.Id, executionId, stepId);
    }

    private static byte[] Content() => Encoding.UTF8.GetBytes("hello world");

    private IssueFlow Issues(string token, Guid companyId, Guid projectId) =>
        new(api.Issues(token), rows, companyId, projectId, cancellationToken);
}
