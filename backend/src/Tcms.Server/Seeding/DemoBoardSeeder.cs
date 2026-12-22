using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;

namespace Tcms.Server.Seeding;

/// <summary>Issues across the project's workflow, some assigned to each person, so the board is not a single stack.</summary>
public sealed class DemoBoardSeeder(
    IWorkflowService workflows,
    IIssueWriteService issues,
    ITransitionService transitions,
    IIssueBlockService blocks,
    IPullRequestSeed pullRequests,
    IProjectClassification classification,
    TimeProvider time)
{
    private const string TaskType = "Task";
    private const string Repository = "acme/test-suites";

    /// <returns>The keys of the issues created, in order: billing logs its hours against the first.</returns>
    public async Task<IReadOnlyList<string>> IssuesAsync(
        DemoCast cast, Guid projectId, bool full, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var workflow = await workflows.WorkflowAsync(cast.Lead, projectId, cancellationToken);
        if (workflow is null)
        {
            report.Note("the project's workflow was unreadable, so no issues were seeded");
            return [];
        }

        if (workflow.Types.FirstOrDefault(type => type.Name == TaskType) is not { } task)
        {
            report.Note($"the project's workflow has no {TaskType} type, so no issues were seeded");
            return [];
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var vocabulary = await classification.VocabularyAsync(projectId, cancellationToken);
        List<string> keys = [];
        foreach (var card in full ? FullBoard(cast) : ThinBoard(cast))
        {
            var written = await issues.CreateAsync(
                cast.Lead,
                new IssueBody(
                    projectId,
                    task.Id,
                    card.Title,
                    card.Description,
                    null,
                    card.Assignee,
                    card.Priority,
                    null,
                    null,
                    null,
                    today.AddDays(card.DueInDays),
                    null,
                    null,
                    keys.Count % 2 == 0,
                    null,
                    null,
                    ValueNamed(vocabulary, "area", card.Area),
                    ValueNamed(vocabulary, "audience", card.Audience),
                    card.Summary),
                DemoIdempotency.Key(projectId, "card", card.Title),
                cancellationToken);
            if (written is not IssueWrite.Created created)
            {
                continue;
            }

            keys.Add(created.View.Key);

            if (workflow.Statuses.FirstOrDefault(status => status.Name == card.Status) is { } target)
            {
                await WalkAsync(cast.Lead, created.View.Key, workflow, target.Id, cancellationToken);
            }

            if (card.BlockedReason is { } reason)
            {
                await blocks.BlockAsync(cast.Lead, created.View.Key, reason, cancellationToken);
            }

            if (card.Pull is { } pull)
            {
                await pullRequests.LinkAsync(
                    created.View.Key,
                    new SeededPullRequest(Repository, pull.Number, $"{created.View.Key} {card.Title}", pull.State, pull.Author, true),
                    cancellationToken);
            }

            if (card.Waiting is { } waiting)
            {
                await pullRequests.WaitAsync(created.View.Key, waiting, cancellationToken);
            }
        }

        report.Line(label, $"{keys.Count} issues across the workflow");
        return keys;
    }

    private static Card[] FullBoard(DemoCast cast) =>
    [
        new("Automate the gift-card checkout case", "Needs the sandbox to support partial captures.",
            Priority.HIGH, "Working", cast.Engineer, 9, "The sandbox does not support partial captures yet.",
            new DemoPull(101, PullRequestState.DRAFT, "gift-card-author"),
            Area: "Checkout", Audience: "Internal", Summary: "The gift-card checkout is tested automatically"),
        new("Rewrite the search filter cases after the facet change",
            "The facet names all changed; the cases still name the old ones.", Priority.MEDIUM, "Working", cast.Tester, 4, null, new DemoPull(102, PullRequestState.OPEN, "search-author"),
            Area: "Search", Audience: "Internal", Summary: "Search filter tests match the new filter names"),
        new("Review the release test plan", "Needs a second pair of eyes before the release meeting.",
            Priority.HIGH, "In review", cast.Lead, 2, null, new DemoPull(103, PullRequestState.MERGED, "plan-author"),
            MergeWaitingReason.NEEDS_SECOND_PERSON),
        new("Retire the duplicated smoke cases", "Three of them test the same thing twice.", Priority.LOW, null, cast.Engineer, 21),
        new("Write the accessibility sweep charter", null, Priority.MEDIUM, null, cast.Tester, 14,
            Area: "Storefront", Audience: "Customer facing"),
        new("Move the nightly run to the new agent pool", "Done — the schedule now points at pool B.",
            Priority.MEDIUM, "Done", cast.Engineer, -3, null, new DemoPull(98, PullRequestState.MERGED, "pool-author")),
    ];

    private static Card[] ThinBoard(DemoCast cast) =>
        [new("Triage the offline queue failures", null, Priority.HIGH, null, cast.Engineer, 7)];

    /// <summary>
    /// The direct move first, which every project that keeps the seeded workflow allows; else one step at a time along the
    /// positions. A refusal leaves the card where it is: demo data never stops the seed over a column.
    /// </summary>
    private async Task WalkAsync(
        Guid actorId, string key, ProjectWorkflow workflow, Guid target, CancellationToken cancellationToken)
    {
        if (await MovedAsync(actorId, key, target, cancellationToken))
        {
            return;
        }

        var line = workflow.Statuses.OrderBy(status => status.Position).ToList();
        var destination = line.FindIndex(status => status.Id == target);
        for (var step = 1; step <= destination; step++)
        {
            if (!await MovedAsync(actorId, key, line[step].Id, cancellationToken))
            {
                return;
            }
        }
    }

    private async Task<bool> MovedAsync(Guid actorId, string key, Guid statusId, CancellationToken cancellationToken) =>
        await transitions.MoveAsync(actorId, key, statusId, cancellationToken)
            is TrackerGate<TransitionOutcome>.Allowed { Value: TransitionOutcome.Moved };

    /// <summary>Null when the card names none, or the project's list does not hold it.</summary>
    private static Guid? ValueNamed(IReadOnlyList<ClassificationDimension> vocabulary, string dimension, string? name) =>
        vocabulary.FirstOrDefault(candidate => candidate.Key == dimension)?.Values.FirstOrDefault(value => value.Name == name)?.Id;

    private sealed record Card(
        string Title,
        string? Description,
        Priority Priority,
        string? Status,
        Guid Assignee,
        int DueInDays,
        string? BlockedReason = null,
        DemoPull? Pull = null,
        MergeWaitingReason? Waiting = null,
        string? Area = null,
        string? Audience = null,
        string? Summary = null);

    private sealed record DemoPull(int Number, PullRequestState State, string Author);
}
