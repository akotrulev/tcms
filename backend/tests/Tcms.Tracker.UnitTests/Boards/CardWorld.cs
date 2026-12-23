using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;
using SettingsEntity = Tcms.Project.Persistence.ProjectSettings;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>
/// One project's rows, built by the entities' own factories: the statuses New, Doing, Blocked and Done, the types Epic, Story
/// and Sub-task, and the issues, moves, labels, people and linked cases a test adds.
/// </summary>
internal sealed class CardWorld
{
    public static readonly DateTimeOffset Filed = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly Today = new(2026, 7, 10);

    public static readonly Guid New = Id(1);
    public static readonly Guid Doing = Id(2);
    public static readonly Guid Blocked = Id(3);
    public static readonly Guid Done = Id(4);
    public static readonly Guid Epic = Id(11);
    public static readonly Guid Story = Id(12);
    public static readonly Guid SubTask = Id(13);
    public static readonly Guid Reader = Id(20);

    private readonly List<IssueRow> issues = [];
    private readonly List<IssueTransitionRow> transitions = [];
    private readonly List<(Guid IssueId, Label Label)> labels = [];
    private readonly Dictionary<Guid, UserRef> people = [];
    private readonly Dictionary<Guid, ReleaseRef> releases = [];
    private readonly Dictionary<Guid, StackRef> stacks = [];
    private readonly List<BoardOpenRelease> openReleases = [];
    private readonly List<(Guid IssueId, Guid CaseId)> links = [];
    private readonly Dictionary<Guid, string> lastKinds = [];

    public ReviewSettings Policy { get; set; } = SettingsEntity.Defaults;

    public IssueNeeds Needs { get; set; } = IssueNeeds.None;

    /// <summary>The newest test verdict of each issue that has one.</summary>
    public Dictionary<Guid, CardVerdict> Verdicts { get; } = [];

    public Dictionary<Guid, int> RefinementWaiting { get; } = [];

    public static Guid Id(int n) => new($"00000000-0000-7000-8000-{n:D12}");

    public IssueRow Add(
        Guid type,
        Guid? status = null,
        IssueRow? parent = null,
        Guid? assignee = null,
        Priority priority = Priority.MEDIUM,
        DateOnly? due = null,
        double? estimate = null,
        Guid? release = null,
        decimal? rank = null,
        string? criteria = null,
        Guid? stack = null,
        bool included = false,
        DateTimeOffset? enteredStatus = null)
    {
        var n = issues.Count + 1;
        IReadOnlyList<AcceptanceCriteria> agreed = criteria is null ? [] : [new(false, Id(900 + n), 0, criteria)];
        var edit = new IssueEdit($"issue {n}", null, agreed, priority, estimate, null, null, due, assignee);
        var issue = IssueRow.Create(
            Id(100 + n), default, default, $"ACME-{n}", n, type, status ?? New, parent?.Id, edit, new IssuePlacement(stack, release, included),
            false, default, null, Filed);
        issue.RankAt(rank ?? n * 1024);
        if (enteredStatus is { } entered)
        {
            issue.MoveTo(issue.StatusId, false, IssuePlacement.Of(issue), Reader, entered);
        }

        issues.Add(issue);
        return issue;
    }

    public void Allow(Guid from, Guid to) => transitions.Add(IssueTransitionRow.Allow(default, default, from, to));

    public void Person(Guid id, string name) => people[id] = new UserRef(null, name, "someone@example.test", id);

    public void Release(Guid id, string version, ReleaseStatus status = ReleaseStatus.OPEN) =>
        releases[id] = new ReleaseRef(id, status, null, version);

    public void Stack(Guid id, string name) => stacks[id] = new StackRef(id, name);

    /// <summary>An active stack's open release, in the order added.</summary>
    public void Offer(Guid stackId, string stackName, Guid releaseId, string version) =>
        openReleases.Add(new BoardOpenRelease(releaseId, stackId, stackName, version));

    public void Tag(IssueRow issue, Guid labelId, string name) => labels.Add((issue.Id, new Label("label-1", labelId, name)));

    /// <summary>Links a case to the issue; <paramref name="lastKind"/> null is a case never run.</summary>
    public void Link(IssueRow issue, Guid caseId, string? lastKind)
    {
        links.Add((issue.Id, caseId));
        if (lastKind is not null)
        {
            lastKinds[caseId] = lastKind;
        }
    }

    public ProjectCards Cards(Guid? userId = null)
    {
        var catalogue = new IssueCatalogue(
            new[]
            {
                IssueTypeEntity.Create(Epic, default, default, "Epic", IssueLevel.EPIC, false, 0),
                IssueTypeEntity.Create(Story, default, default, "Story", IssueLevel.STORY, true, 1),
                IssueTypeEntity.Create(SubTask, default, default, "Sub-task", IssueLevel.TASK, true, 2),
            }.ToDictionary(type => type.Id),
            new[]
            {
                IssueStatusRow.Create(New, default, default, "New", IssueStatusKind.NOT_STARTED, 0),
                IssueStatusRow.Create(Doing, default, default, "Doing", IssueStatusKind.IN_PROGRESS, 1),
                IssueStatusRow.Create(Blocked, default, default, "Blocked", IssueStatusKind.IN_PROGRESS, 2),
                IssueStatusRow.Create(Done, default, default, "Done", IssueStatusKind.DONE, 3),
            }.ToDictionary(status => status.Id));
        var linked = new LinkedCases(links.ToLookup(link => link.IssueId, link => link.CaseId), lastKinds);
        var rows = new ProjectRows(issues, catalogue, transitions, labels, people, releases, linked, Policy, stacks, openReleases, Needs, Verdicts, RefinementWaiting);
        return new ProjectCards(rows, userId ?? Reader, Today);
    }

    public static BoardScope Everything { get; } = new(new HashSet<Guid> { New, Doing, Blocked, Done }, []);
}
