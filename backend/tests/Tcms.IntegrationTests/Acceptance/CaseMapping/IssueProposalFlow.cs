using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Acceptance.PullRequests;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// What a proposal test arranges in a <see cref="StacksWorld"/>: stories of the project's area <paramref name="area"/>, proposals
/// filed for them by the Member's assistant, and the outbox delivered.
/// </summary>
public sealed class IssueProposalFlow(ApiClient api, StacksWorld world, Guid area, CancellationToken cancellationToken)
{
    public const string Why = "No case covers it.";

    /// <summary>A story of the world's project in the area.</summary>
    public async Task<string> StoryAsync(string title)
    {
        var issues = api.Issues(world.Member.Token);
        var typeId = await issues.TypeIdAsync(world.Project, "Story", cancellationToken);
        var issue = await issues.CreateAsync(IssueBodies.New(world.Project, typeId, title).With("areaId", area), cancellationToken);
        return issue.Key;
    }

    /// <summary>A story of the world's other project.</summary>
    public async Task<string> OtherProjectStoryAsync(string title)
    {
        var issues = api.Issues(world.Member.Token);
        var typeId = await issues.TypeIdAsync(world.OtherProject, "Story", cancellationToken);
        var issue = await issues.CreateAsync(IssueBodies.New(world.OtherProject, typeId, title), cancellationToken);
        return issue.Key;
    }

    public async Task<string> DeletedStoryAsync(string title)
    {
        var key = await StoryAsync(title);
        var deleted = await api.Issues(world.Manager.Token).DeleteRawAsync(key, cancellationToken);
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"DELETE /api/v1/issues/{key}: {deleted.Content}");
        return key;
    }

    public Task<RestResponse> FileRawAsync(string title, string? issueKey, string? reason = Why) =>
        api.AiProposals(world.MemberAssistant.Token).FileRawAsync(
            world.Project, IssueProposalBodies.Filing(title, issueKey, reason), null, cancellationToken);

    /// <summary>Files <paramref name="title"/> as the Member's assistant, expecting <c>201</c>.</summary>
    public async Task<IssueProposalDto> FileAsync(string title, string? issueKey, string? reason = Why)
    {
        var response = await FileRawAsync(title, issueKey, reason);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"filing '{title}' for {issueKey}: {response.Content}");
        return ApiClient.Deserialize<IssueProposalDto>(response);
    }

    public async Task FileEachAsync(string issueKey, params string[] titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        foreach (var title in titles)
        {
            await FileAsync(title, issueKey);
        }
    }

    /// <summary>A proposal of the other project, filed by the Member: the assistant is connected to the first project only.</summary>
    public async Task<IssueProposalDto> FileInOtherProjectAsync(string title, string issueKey)
    {
        var response = await api.AiProposals(world.Member.Token).FileRawAsync(
            world.OtherProject, IssueProposalBodies.Filing(title, issueKey, Why), null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"filing '{title}' for {issueKey}: {response.Content}");
        return ApiClient.Deserialize<IssueProposalDto>(response);
    }

    public Task<IssueProposalDto> ReadAsync(Guid proposalId) =>
        new IssueProposalClient(api, world.Member.Token).GetAsync(world.Project, proposalId, HttpStatusCode.OK, cancellationToken);

    /// <summary>The issue's waiting proposals, as the Member lists them.</summary>
    public Task<AiProposalPageDto> WaitingAsync(string issueKey) =>
        new IssueProposalClient(api, world.Member.Token).ListAsync(world.Project, issueKey, HttpStatusCode.OK, cancellationToken);

    public async Task<IReadOnlyList<Guid>> LinkedCaseIdsAsync(string issueKey)
    {
        var linked = await new IssueProposalClient(api, world.Member.Token)
            .LinkedCasesAsync(issueKey, HttpStatusCode.OK, cancellationToken);
        return linked.Select(testCase => testCase.CaseId).ToList();
    }

    /// <summary>Delivers the company's due outbox rows: the host's fake clock never fires the dispatcher.</summary>
    public Task DeliverAsync() => OutboxDrain.CompanyAsync(world.Company, cancellationToken);
}
