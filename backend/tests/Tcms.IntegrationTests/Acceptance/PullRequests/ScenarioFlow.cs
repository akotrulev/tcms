using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>What two racing last merges left across <see cref="RaceOutcome.Statuses"/> issues.</summary>
public sealed record RaceOutcome(IReadOnlyList<string> Statuses, long ReleaseGain, IReadOnlyList<int> Memberships, IReadOnlyList<HttpStatusCode> Answers);

/// <summary>The state of a pull request's link after racing deliveries.</summary>
public sealed record RacedLink(string State, DateTimeOffset UpdatedAt);

/// <summary>
/// The multi-step arrangements of plan 038's cases that more than one class repeats: an issue a pull request may not move, a workflow move put back, a pull request
/// change by name, and the two races (X-11, case 081). Cases 080 and 081 race over HTTP and the per-company dispatcher; two replicas of the host are not built (plan D16).
/// </summary>
public sealed class ScenarioFlow(
    PullRequestFlow flow, BoardStage stage, ApiClient api, BoardWorld world, StackProbe stacks, CancellationToken cancellationToken)
{
    /// <summary>An issue that no pull request moves: <c>D-R</c> Done in the open release, or <c>WD</c> in a Manager-added DONE-kind status.</summary>
    public async Task<string> OutOfReachAsync(BoardProject project, string kind)
    {
        switch (kind)
        {
            case "D-R":
                return await flow.TaskDoneInReleaseAsync(project, project.Main, "D-R");
            case "WD":
                await stage.AddWontDoAsync(project);
                return await flow.TaskInAsync(project, "Won't do", "WD");
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "No such out-of-reach issue.");
        }
    }

    /// <summary>The Manager puts the move between the statuses of two roles back into the workflow.</summary>
    public async Task RestoreMoveAsync(BoardProject project, IssueStatusRole from, IssueStatusRole to)
    {
        var document = await stage.WorkflowAsync(project);
        var response = await api.Workflows(world.Manager.Token).PutJsonRawAsync(
            project.Id, document.AsBody([], [(await stage.StatusAsync(project, from), await stage.StatusAsync(project, to))]), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/workflow restoring a move: {response.Content}");
    }

    /// <summary>The delivery <paramref name="change"/> names, for the pull request <paramref name="number"/>; an edit-out leaves the key out of title, head and body.</summary>
    public static PullRequestPayload ChangeOf(Hook hook, GridChange change, string key, int number, int minute)
    {
        ArgumentNullException.ThrowIfNull(hook);
        var title = $"{key} change";
        return change switch
        {
            GridChange.Opened => hook.Opened(number, title, minute),
            GridChange.Reopened => hook.Reopened(number, title, minute),
            GridChange.ReadyForReview => hook.Ready(number, title, minute),
            GridChange.OpenedDraft => hook.Draft(number, title, minute),
            GridChange.ReopenedDraft => hook.Reopened(number, title, minute) with { Draft = true },
            GridChange.ToDraft => hook.ToDraft(number, title, minute),
            GridChange.Closed => hook.Closed(number, title, minute),
            GridChange.EditedKeyOut => hook.Edited(number, "no key here", minute),
            GridChange.MergedDefault => hook.Merged(number, title, minute),
            GridChange.MergedElsewhere => hook.MergedInto("release/2", number, title, minute),
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "No such change."),
        };
    }

    /// <summary>X-11: <paramref name="count"/> issues, each with two ready pull requests, whose two merges are posted at once and drained by two dispatchers at once.</summary>
    public async Task<RaceOutcome> TwoLastMergesAsync(BoardProject project, Hook hook, int count)
    {
        var keys = new List<string>();
        for (var index = 0; index < count; index++)
        {
            var key = await flow.TaskInAsync(project, "To do", $"Race {index}");
            keys.Add(key);
            await flow.DeliverAsync(hook, hook.Opened(8000 + (index * 2), $"{key} first", 1));
            await flow.DeliverAsync(hook, hook.Opened(8001 + (index * 2), $"{key} second", 2));
        }

        var before = await flow.InReleaseAsync(project.Main.OpenRelease);
        var posts = keys
            .SelectMany((key, index) => new[]
            {
                flow.QueueAsync(hook, hook.Merged(8000 + (index * 2), $"{key} first", 3)),
                flow.QueueAsync(hook, hook.Merged(8001 + (index * 2), $"{key} second", 3)),
            })
            .ToList();
        var answers = await Task.WhenAll(posts);
        await Task.WhenAll(flow.DrainAsync(hook), flow.DrainAsync(hook));
        await flow.DrainAsync(hook);

        var statuses = new List<string>();
        var memberships = new List<int>();
        foreach (var key in keys)
        {
            var marks = await flow.MarksAsync(key);
            statuses.Add(marks.StatusName);
            memberships.Add(marks.ReleaseId == project.Main.OpenRelease && marks.IncludedAt is not null ? 1 : 0);
        }

        var after = await flow.InReleaseAsync(project.Main.OpenRelease);
        return new RaceOutcome(statuses, after - before, memberships, answers.Select(answer => answer.StatusCode).ToList());
    }

    /// <summary>Case 081: for <paramref name="count"/> pull requests opened at T1, an edit at T5 and a close at T6 posted at once.</summary>
    public async Task<IReadOnlyList<RacedLink>> EditedAndClosedAsync(BoardProject project, Hook hook, int count)
    {
        var keys = new List<string>();
        for (var index = 0; index < count; index++)
        {
            var key = await flow.TaskInAsync(project, "To do", $"Raced {index}");
            keys.Add(key);
            await flow.DeliverAsync(hook, hook.Opened(8100 + index, $"{key} x", 1));
        }

        var posts = keys
            .SelectMany((key, index) => new[]
            {
                flow.QueueAsync(hook, hook.Edited(8100 + index, $"{key} edited", 5)),
                flow.QueueAsync(hook, hook.Closed(8100 + index, $"{key} x", 6)),
            })
            .ToList();
        await Task.WhenAll(posts);
        await Task.WhenAll(flow.DrainAsync(hook), flow.DrainAsync(hook));
        await flow.DrainAsync(hook);

        var links = new List<RacedLink>();
        foreach (var key in keys)
        {
            var link = (await flow.LinksAsync(key)).Single();
            links.Add(new RacedLink(link.State, link.GithubUpdatedAt));
        }

        return links;
    }

    /// <summary>An issue of Yard through <paramref name="hook"/>'s repository (which names no stack) opened and merged, so that it waits for a stack.</summary>
    public async Task<string> WaitingForAStackAsync(Hook hook, int number, string title = "Waiting card")
    {
        ArgumentNullException.ThrowIfNull(hook);
        var key = await flow.TaskInAsync(world.Yard, "To do", title);
        await flow.DeliverAsync(hook, hook.Opened(number, $"{key} x", 1));
        await flow.DeliverAsync(hook, hook.Merged(number, $"{key} x", 2));
        return key;
    }

    /// <summary>The one thing that clears a card's wait for a stack, by <paramref name="path"/> (case 055's six).</summary>
    public async Task ClearWaitingAsync(string path, Hook hook, string key)
    {
        ArgumentNullException.ThrowIfNull(hook);
        var project = world.Yard;
        var moves = await stage.MovesAsync(project, world.Member.Token);
        var issues = api.Issues(world.Member.Token);
        switch (path)
        {
            case "dropped on In release with a stack":
                Assert.That((await moves.ByBoardAsync(key, IssueStatusRole.DONE, project.Frontend.Id)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
                break;
            case "added to the release after picking a stack":
                await issues.UpdateAsync(key, new CaseBody().With("stackId", project.Frontend.Id), cancellationToken);
                Assert.That((await moves.ByIncludeAsync(key)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
                break;
            case "transitioned to Won't do":
                var wontDo = await stage.AddWontDoAsync(project);
                Assert.That((await issues.TransitionRawAsync(key, wontDo, cancellationToken)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
                break;
            case "a new pull request opens":
                await flow.DeliverAsync(hook, hook.Opened(5590, $"{key} again", 10));
                break;
            case "a pull request is reopened":
                await flow.DeliverAsync(hook, hook.Closed(5591, $"{key} again", 10));
                await flow.DeliverAsync(hook, hook.Reopened(5591, $"{key} again", 11));
                break;
            case "a draft opens":
                await flow.DeliverAsync(hook, hook.Draft(5592, $"{key} again", 10));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(path), path, "No such clearing path.");
        }
    }

    /// <summary>A Solo issue, review-to-close on and assigned to Milo, in review through a pull request and merged: it waits for a second person.</summary>
    public async Task<string> WaitingForASecondPersonAsync(BoardProject solo, Hook hook, int number)
    {
        ArgumentNullException.ThrowIfNull(hook);
        await stage.ReviewToCloseAsync(solo, true);
        var key = await flow.TaskInAsync(solo, "To do", "Second person");
        await flow.DeliverAsync(hook, hook.Opened(number, $"{key} x", 1));
        await flow.DeliverAsync(hook, hook.Merged(number, $"{key} x", 2));
        return key;
    }

    /// <summary>A Solo issue merged where the workflow has no move In review → Done: it waits for a person to finish it.</summary>
    public async Task<string> WaitingForAMoveAsync(BoardProject solo, Hook hook, int number)
    {
        ArgumentNullException.ThrowIfNull(hook);
        var key = await flow.TaskInAsync(solo, "To do", "Forbidden move");
        await flow.DeliverAsync(hook, hook.Opened(number, $"{key} x", 1));
        await stage.RemoveMoveAsync(solo, IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE);
        await flow.DeliverAsync(hook, hook.Merged(number, $"{key} x", 2));
        return key;
    }

    /// <summary>The card the project's building board lists for <paramref name="key"/>, read as Milo.</summary>
    public async Task<BoardIssueCard> CardOfAsync(BoardProject project, string key) =>
        await (await stage.MovesAsync(project, world.Member.Token)).CardAsync(key);

    /// <summary>The stack name, or empty for none.</summary>
    public async Task<string> StackNameAsync(Guid? stackId) =>
        stackId is { } id ? await stacks.StackNameOfAsync(world.Company, id, cancellationToken) : string.Empty;
}
