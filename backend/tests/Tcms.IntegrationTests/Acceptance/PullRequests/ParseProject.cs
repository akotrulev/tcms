using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>TD2's Parse project: key <c>PRS</c>, issues <c>PRS-1</c>…<c>PRS-3</c> (tasks To do), <c>PRS-4</c> an epic, nothing else; repository <c>acme/parse</c>.</summary>
public sealed record ParseWorld(BoardProject Project, Hook Hook, string One, string Two, string Three, string Epic);

/// <summary>Builds <see cref="ParseWorld"/>, and the ways a pull request can name an issue.</summary>
public sealed class ParseProjectStage(PullRequestFlow flow, BoardStage stage)
{
    public async Task<ParseWorld> BuildAsync()
    {
        var project = await stage.ProjectAsync("PRS", ProjectShape.Solo);
        var one = await flow.TaskInAsync(project, "To do", "Parse one");
        var two = await flow.TaskInAsync(project, "To do", "Parse two");
        var three = await flow.TaskInAsync(project, "To do", "Parse three");
        var epic = await stage.CardAsync(project, IssueStatusRole.TO_DO, "Parse epic", null, Placement.None, null, "Epic");
        return new ParseWorld(project, await flow.ConnectAsync(project, "acme/parse"), one, two, three, epic);
    }
}

/// <summary>A pull request naming <paramref name="key"/> the way TD2's W-6 and cases 017 name it: in the title, in the head branch, or after a closing word.</summary>
public static class ReferencingWays
{
    public static PullRequestPayload Naming(Hook hook, string way, string key, int number, int minute) => way switch
    {
        "title" => hook.Opened(number, $"Work on {key}", minute),
        "branch" => hook.Opened(number, "Work", minute) with { Head = $"{key.ToLowerInvariant()}-login" },
        "description" => hook.Opened(number, "Work", minute) with { Description = $"Fixes {key}" },
        "mention" => hook.Opened(number, "Work", minute) with { Description = $"See {key} for context" },
        _ => throw new ArgumentOutOfRangeException(nameof(way), way, "No such way to name an issue."),
    };
}
