using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>What Complete left of the card: status, stack and release by name, whether the work is stamped into the release, and the waiting reason.</summary>
public sealed record CompleteOutcome(string Status, string? Stack, string? Release, bool Included, string? Waiting);

/// <summary>
/// TD2's W-C and W-C2: the project, repository and issue a source row names, the gate a column sets, an opened delivery and then a merged one, one drain.
/// The stacks are found by name, so the literal "Core 1.0.0" of the table is staged as Yard's one remaining active stack, Backend 1.1.0 (plan D16).
/// </summary>
public sealed class CompleteGridFlow(
    PullRequestFlow flow, BoardStage stage, StackProbe stacks, PullRequestProbe pulls, Seed seed, BoardWorld world, CancellationToken cancellationToken)
{
    public async Task<CompleteOutcome> RunAsync(string source, string gate)
    {
        var assigned = gate != "c2";
        var reviewToClose = gate is "c2" or "c3" or "c5";
        var workflowBlocks = gate is "c4" or "c5";
        var (project, repository, key) = await ArrangeAsync(source, assigned);
        var hook = await flow.ConnectAsync(project, repository.FullName, repository.StackId);
        await stage.ReviewToCloseAsync(project, reviewToClose);
        if (workflowBlocks)
        {
            await stage.RemoveMoveAsync(project, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);
        }

        await flow.DeliverAsync(hook, hook.Opened(1, $"{key} change", 1));
        await flow.DeliverAsync(hook, hook.Merged(1, $"{key} change", 2));
        return await ObserveAsync(key);
    }

    public async Task<CompleteOutcome> RunDoneAsync(string row)
    {
        var project = await stage.ProjectAsync(row == "D4" ? "BRE" : "YRX", row == "D4" ? ProjectShape.Bare : ProjectShape.Yard);
        var key = await stage.CardAsync(project, IssueStatusRole.DONE, "Done outside a release", null, Placement.None, world.Member.Id);
        if (row == "D2")
        {
            await stage.ReviewToCloseAsync(project, true);
            await stage.RemoveMoveAsync(project, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);
        }

        Guid? repositoryStack = row is "D1" or "D2" ? project.Frontend.Id : null;
        var hook = await flow.ConnectAsync(project, "acme/done-row", repositoryStack);
        await flow.DeliverAsync(hook, hook.Opened(1, $"{key} change", 1));
        await flow.DeliverAsync(hook, hook.Merged(1, $"{key} change", 2));
        return await ObserveAsync(key);
    }

    private async Task<CompleteOutcome> ObserveAsync(string key)
    {
        var marks = await flow.MarksAsync(key);
        var issue = await flow.ReadAsync(key);
        var stack = marks.StackId is { } stackId ? await stacks.StackNameOfAsync(world.Company, stackId, cancellationToken) : null;
        var release = marks.ReleaseId is { } releaseId ? await pulls.ReleaseVersionAsync(world.Company, releaseId, cancellationToken) : null;
        return new CompleteOutcome(marks.StatusName, stack, release, marks.IncludedAt is not null, issue.MergeWaiting?.ToString());
    }

    private async Task<(BoardProject Project, RepositoryOf Repository, string Key)> ArrangeAsync(string source, bool assigned)
    {
        var assignee = assigned ? world.Member.Id : (Guid?)null;
        switch (source)
        {
            case "S1":
                var s1 = await stage.ProjectAsync("YRX", ProjectShape.Yard);
                return (s1, new RepositoryOf("acme/yard-web", s1.Frontend.Id), await InReviewAsync(s1, s1.Backend, assignee));
            case "S2":
                var s2 = await stage.ProjectAsync("ARC", ProjectShape.Solo);
                var alpha = await stage.StackRowAsync(s2, "Alpha", false);
                await stage.StackRowAsync(s2, "Beta", false);
                var s2Key = await InReviewAsync(s2, new BoardStack(alpha, Guid.Empty), assignee);
                await seed.StackArchivedRowAsync(world.Company, alpha, cancellationToken);
                return (s2, new RepositoryOf("acme/arc", null), s2Key);
            case "S3":
                var s3 = await stage.ProjectAsync("YRX", ProjectShape.Yard);
                return (s3, new RepositoryOf("acme/yard-web", s3.Frontend.Id), await InReviewAsync(s3, null, assignee));
            case "S4":
                var s4 = await stage.ProjectAsync("MON", ProjectShape.Yard);
                await seed.StackArchivedRowAsync(world.Company, s4.Frontend.Id, cancellationToken);
                return (s4, new RepositoryOf("acme/mono", s4.Main.Id), await InReviewAsync(s4, null, assignee));
            case "S5":
                var s5 = await stage.ProjectAsync("SLO", ProjectShape.Solo);
                return (s5, new RepositoryOf("acme/solo", null), await InReviewAsync(s5, null, assignee));
            case "S6":
                var s6 = await stage.ProjectAsync("YRX", ProjectShape.Yard);
                return (s6, new RepositoryOf("acme/yard-api", null), await InReviewAsync(s6, null, assignee));
            case "S7":
                var s7 = await stage.ProjectAsync("BRE", ProjectShape.Bare);
                return (s7, new RepositoryOf("acme/bare", null), await InReviewAsync(s7, null, assignee));
            case "S8 cut":
                var cut = await stage.ProjectAsync("CLD", ProjectShape.Cold);
                return (cut, new RepositoryOf("acme/cold", null), await FrozenAsync(cut, cut.Backend.Id, cut.CutRelease, assignee));
            case "S8 closed":
                var closed = await stage.ProjectAsync("CLD", ProjectShape.Cold);
                return (closed, new RepositoryOf("acme/cold", null), await FrozenAsync(closed, closed.Stacks["Shipped"].Id, closed.ClosedRelease, assignee));
            default:
                throw new ArgumentOutOfRangeException(nameof(source), source, "No such stack source.");
        }
    }

    private async Task<string> InReviewAsync(BoardProject project, BoardStack? own, Guid? assignee)
    {
        var key = await stage.CardAsync(project, IssueStatusRole.TO_DO, "Complete cell", null, Placement.None, assignee);
        if (own is not null)
        {
            await seed.PlaceIssueRowAsync(world.Company, key, own.Id, null, null, cancellationToken);
        }

        return key;
    }

    private async Task<string> FrozenAsync(BoardProject project, Guid stack, Guid? release, Guid? assignee)
    {
        var key = await stage.CardAsync(project, IssueStatusRole.IN_REVIEW, "Frozen cell", null, Placement.None, assignee);
        await seed.PlaceIssueRowAsync(world.Company, key, stack, release, BoardStage.FrozenStamp, cancellationToken);
        return key;
    }

    private sealed record RepositoryOf(string FullName, Guid? StackId);
}
