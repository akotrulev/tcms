namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// A connected repository: where GitHub would post (<see cref="Path"/>), the secret shown once at connect, and the name GitHub calls the repository.
/// The factories write TD2's SEND shorthand: <c>title</c> names the issue, the head branch is <c>work-&lt;n&gt;</c>, the minute is <c>T&lt;k&gt;</c>.
/// </summary>
public sealed record Hook(Guid ConnectionId, Guid RepositoryId, Guid ProjectId, Guid CompanyId, string Path, string Secret, string FullName, string ManagerToken)
{
    public string UrlOf(int number) => $"https://github.com/{FullName}/pull/{number}";

    public PullRequestPayload Opened(int number, string title, int minute) => Make("opened", number, title, minute);

    public PullRequestPayload Draft(int number, string title, int minute) => Make("opened", number, title, minute) with { Draft = true };

    public PullRequestPayload Reopened(int number, string title, int minute) => Make("reopened", number, title, minute);

    public PullRequestPayload Ready(int number, string title, int minute) => Make("ready_for_review", number, title, minute);

    public PullRequestPayload ToDraft(int number, string title, int minute) => Make("converted_to_draft", number, title, minute) with { Draft = true };

    public PullRequestPayload Edited(int number, string title, int minute) => Make("edited", number, title, minute);

    public PullRequestPayload Closed(int number, string title, int minute) => Make("closed", number, title, minute);

    public PullRequestPayload Merged(int number, string title, int minute) => Make("closed", number, title, minute) with { Merged = true };

    public PullRequestPayload MergedInto(string branch, int number, string title, int minute) => Merged(number, title, minute) with { Base = branch };

    private PullRequestPayload Make(string action, int number, string title, int minute) =>
        new(action, number, FullName, Stamp.At(minute)) { Title = title, Head = $"work-{number}" };
}
