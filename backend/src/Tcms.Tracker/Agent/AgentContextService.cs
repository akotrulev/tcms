using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Findings;
using DocLinkView = Tcms.Http.Contract.IssueDocLink;
using IssueView = Tcms.Http.Contract.Issue;

namespace Tcms.Tracker.Agent;

/// <summary>
/// One task with what is needed to work it — the Java <c>AgentContextService</c>. It composes the module's own gated reads and adds
/// no gate, so a token scoped to one project answers nothing about another.
/// </summary>
internal sealed class AgentContextService(
    IssueService issues, DocLinkService docLinks, IProjectRepositories repositories, FindingReader findings)
{
    /// <summary>Null for no such issue, or one in a project this caller or token cannot reach.</summary>
    public async Task<AgentTaskContext?> ContextAsync(Guid userId, string key, CancellationToken cancellationToken)
    {
        if (await issues.FindAsync(userId, key, cancellationToken) is not { } issue)
        {
            return null;
        }

        var story = StoryKey(issue) is { } storyKey ? await issues.FindAsync(userId, storyKey, cancellationToken) : null;
        var epic = issue.EpicKey is { } epicKey ? await issues.FindAsync(userId, epicKey, cancellationToken) : null;
        return new AgentTaskContext(
            epic: epic is null ? null : new AgentEpicContext(epic.Description, epic.Key, epic.Title),
            failedVerdict: await WithFindingAsync(FailedVerdictOf(issue), cancellationToken),
            issue: issue,
            needs: issue.Needs,
            repositories: await repositories.ForProjectAsync(issue.ProjectId, cancellationToken),
            specExcerpts: Excerpts(await docLinks.ListAsync(userId, key, cancellationToken) ?? []),
            story: story is null ? null : Story(story));
    }

    /// <summary>The verdict with the report of the finding that recorded it, when one did.</summary>
    private async Task<TestVerdict?> WithFindingAsync(TestVerdict? verdict, CancellationToken cancellationToken) =>
        verdict is { FindingId: { } finding }
            ? verdict with { Finding = await findings.ReadAsync(finding, cancellationToken) }
            : verdict;

    /// <summary>Why a tester failed the task: its newest verdict, while that is a failure and the task is not done again.</summary>
    internal static TestVerdict? FailedVerdictOf(IssueView issue) =>
        issue.Verdicts is [var latest, ..] && TestStateRules.FailureStands(latest.Result, issue.Status.Kind) ? latest : null;

    /// <summary>The parent's key when the parent is a story: an epic parent is the epic, and has no story to offer.</summary>
    internal static string? StoryKey(IssueView issue) =>
        issue.ParentKey is { } parent && parent != issue.EpicKey ? parent : null;

    internal static AgentStoryContext Story(IssueView story) =>
        new(
            (story.AcceptanceCriteria ?? []).Select(criterion => new AcceptanceCriteria3(criterion.Done, criterion.Text)).ToList(),
            story.Description,
            story.Key,
            story.Title);

    /// <summary>
    /// The linked blocks that carry text. A link quoting nothing is dropped: a model takes it as evidence it has read the spec.
    /// </summary>
    internal static IReadOnlyList<AgentSpecExcerpt> Excerpts(IReadOnlyList<DocLinkView> links) =>
        links
            .Where(link => !string.IsNullOrWhiteSpace(link.BlockExcerpt))
            .Select(link => new AgentSpecExcerpt(link.BlockExcerpt!, link.PageId, link.PageTitle ?? link.ExternalUrl!))
            .ToList();
}
