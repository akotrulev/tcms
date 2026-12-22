using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>The people a stage grants on every project it makes.</summary>
public sealed record BoardPeople(Guid ManagerId, string ManagerToken, Guid MemberId, Guid PeerId);

/// <summary>Where an arranged card stands against its stack's open release.</summary>
public enum Placement
{
    /// <summary>No stack, no release.</summary>
    None,

    /// <summary>A stack and nothing else.</summary>
    Tagged,

    /// <summary>A stack and its open release as the target.</summary>
    Targeting,

    /// <summary>A stack, its open release, and the instant the work entered it.</summary>
    Included,
}

/// <summary>The building board of a project: its id and the column whose default status holds each role.</summary>
public sealed record BuildingBoard(
    Guid Id, IReadOnlyDictionary<IssueStatusRole, Guid> Columns, IReadOnlyDictionary<IssueStatusRole, Guid> Statuses)
{
    public Guid Column(IssueStatusRole role) => Columns[role];

    public Guid Status(IssueStatusRole role) => Statuses[role];
}

/// <summary>
/// Arranges what plan 037's tests stand on without the operation under test (Q1): projects shaped as TD2's Yard, Solo, Bare and Cold,
/// issues filed through the API as the Manager and then put in a status, a stack and a release by SQL, and the workflow edits a Manager
/// makes. Statuses are found by role, never by name, so a project that still has the old seed fails on the missing role.
/// </summary>
public sealed class BoardStage(
    ApiClient api,
    Seed seed,
    BoardProbe rows,
    TrackerProbe tracker,
    StackProbe stacks,
    Guid company,
    BoardPeople people,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    /// <summary>The instant a Cold project's cut release was cut.</summary>
    public static readonly DateTimeOffset CutAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The instant a Cold project's closed release was closed.</summary>
    public static readonly DateTimeOffset ClosedAt = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    /// <summary>The instant work entered a cut or closed release, before it was frozen.</summary>
    public static readonly DateTimeOffset FrozenStamp = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A project keyed <paramref name="keyPrefix"/>, its Manager, Member and Peer granted, its stacks as <paramref name="shape"/> says.</summary>
    public async Task<BoardProject> ProjectAsync(string keyPrefix, ProjectShape shape)
    {
        var project = await seed.TrackerProjectAsync(company, keyPrefix, $"{keyPrefix} project", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, people.ManagerId, project, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Member, people.MemberId, project, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Member, people.PeerId, project, cancellationToken);
        var mainId = await stacks.StackIdAsync(company, project, "Main", cancellationToken);
        var main = new BoardStack(mainId, await stacks.OpenReleaseIdAsync(company, mainId, cancellationToken));
        var held = new Dictionary<string, BoardStack> { ["Main"] = main };
        Guid? cut = null;
        Guid? closed = null;
        switch (shape)
        {
            case ProjectShape.Yard:
                held["Backend"] = await ApiStackAsync(project, "Backend", "1.1.0");
                held["Frontend"] = await ApiStackAsync(project, "Frontend", "2.0.0");
                await api.Stacks(people.ManagerToken).ArchiveAsync(mainId, HttpStatusCode.OK, cancellationToken);
                break;
            case ProjectShape.Bare:
                await api.Stacks(people.ManagerToken).ArchiveAsync(mainId, HttpStatusCode.OK, cancellationToken);
                break;
            case ProjectShape.Cold:
                await api.Stacks(people.ManagerToken).ArchiveAsync(mainId, HttpStatusCode.OK, cancellationToken);
                var backend = await seed.StackRowAsync(company, project, "Backend", 1, null, cancellationToken);
                cut = await seed.CutReleaseRowAsync(company, project, backend, "1.0.0", CutAt, cancellationToken);
                held["Backend"] = new BoardStack(
                    backend, await seed.OpenReleaseRowAsync(company, project, backend, "1.1.0", null, cancellationToken));
                var shipped = await seed.StackRowAsync(company, project, "Shipped", 2, null, cancellationToken);
                closed = await seed.ClosedReleaseRowAsync(company, project, shipped, "3.0.0", CutAt, ClosedAt, cancellationToken);
                held["Shipped"] = new BoardStack(
                    shipped, await seed.OpenReleaseRowAsync(company, project, shipped, "3.1.0", null, cancellationToken));
                break;
            default:
                break;
        }

        return new BoardProject(project, keyPrefix, held, cut, closed);
    }

    /// <summary>The id of the status of <paramref name="project"/> that holds <paramref name="role"/>; the test fails where none does.</summary>
    public async Task<Guid> StatusAsync(BoardProject project, IssueStatusRole role)
    {
        if (await rows.StatusIdOfRoleAsync(company, project.Id, role, cancellationToken) is not { } id)
        {
            Assert.Fail($"project {project.KeyPrefix} has no status holding {role}: it still has the old seed (plan 037 B2)");
            throw new InvalidOperationException("unreachable");
        }

        return id;
    }

    /// <summary>The first board of <paramref name="kind"/>, by position, with the column of each role's status.</summary>
    public async Task<BuildingBoard> BuildingAsync(BoardProject project)
    {
        var boards = api.Boards(people.ManagerToken);
        var summary = (await boards.ListAsync(project.Id, cancellationToken)).FirstOrDefault(board => board.Kind == BoardKind.BUILDING);
        Assert.That(summary, Is.Not.Null, $"project {project.KeyPrefix} has no BUILDING board");
        var board = await boards.GetAsync(summary!.Id, cancellationToken);
        var columns = new Dictionary<IssueStatusRole, Guid>();
        var statuses = new Dictionary<IssueStatusRole, Guid>();
        foreach (var role in Enum.GetValues<IssueStatusRole>())
        {
            var status = await StatusAsync(project, role);
            var column = board.Columns.FirstOrDefault(candidate => candidate.DefaultStatusId == status);
            Assert.That(column, Is.Not.Null, $"board {board.Name} has no column whose default status holds {role}");
            columns[role] = column!.Id;
            statuses[role] = status;
        }

        return new BuildingBoard(board.Id, columns, statuses);
    }

    /// <summary>The project's first <c>REFINEMENT</c> board.</summary>
    public async Task<Tcms.Http.Contract.Board> RefinementAsync(BoardProject project)
    {
        var boards = api.Boards(people.ManagerToken);
        var summary = (await boards.ListAsync(project.Id, cancellationToken)).FirstOrDefault(board => board.Kind == BoardKind.REFINEMENT);
        Assert.That(summary, Is.Not.Null, $"project {project.KeyPrefix} has no REFINEMENT board: it still has the old seed (plan 037 B2)");
        return await boards.GetAsync(summary!.Id, cancellationToken);
    }

    /// <summary>The ways to move <paramref name="project"/>'s cards as the bearer of <paramref name="token"/>.</summary>
    public async Task<BoardMoves> MovesAsync(BoardProject project, string token) =>
        new(api, await BuildingAsync(project), token, cancellationToken);

    /// <summary>An issue of <paramref name="typeName"/> filed through the API as the Manager, with <paramref name="members"/> added to the body; a Sub-task gets a story filed for it first.</summary>
    public async Task<string> CreateAsync(
        BoardProject project, string typeName, string title, params (string Name, object? Value)[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var issues = api.Issues(people.ManagerToken);
        var body = IssueBodies.New(project.Id, await issues.TypeIdAsync(project.Id, typeName, cancellationToken), title);
        foreach (var (name, value) in members)
        {
            body = body.With(name, value);
        }

        if (typeName == "Sub-task" && !body.Names.Contains("parentKey"))
        {
            body = body.With("parentKey", await CreateAsync(project, "Story", $"Parent of {title}"));
        }

        return (await issues.CreateAsync(body, cancellationToken)).Key;
    }

    /// <summary>An issue put into the status holding <paramref name="role"/> and, with a <paramref name="stack"/>, placed as <paramref name="placement"/> says.</summary>
    public async Task<string> CardAsync(
        BoardProject project,
        IssueStatusRole role,
        string title,
        BoardStack? stack = null,
        Placement placement = Placement.None,
        Guid? assignee = null,
        string typeName = "Task")
    {
        var key = assignee is { } person
            ? await CreateAsync(project, typeName, title, ("assigneeId", person))
            : await CreateAsync(project, typeName, title);
        await seed.IssueInStatusRowAsync(company, key, await StatusAsync(project, role), now, cancellationToken);
        if (stack is not null)
        {
            var release = placement is Placement.Targeting or Placement.Included ? stack.OpenRelease : (Guid?)null;
            var included = placement == Placement.Included ? now : (DateTimeOffset?)null;
            await seed.PlaceIssueRowAsync(company, key, stack.Id, release, included, cancellationToken);
        }

        return key;
    }

    /// <summary>A card of a Cold project in <paramref name="role"/>, stacked in Backend and held by its cut release, or in Shipped's closed one.</summary>
    public async Task<string> FrozenCardAsync(BoardProject project, IssueStatusRole role, string title, bool closed)
    {
        var key = await CardAsync(project, role, title);
        var stack = closed ? project.Stacks["Shipped"] : project.Backend;
        var release = closed ? project.ClosedRelease : project.CutRelease;
        await seed.PlaceIssueRowAsync(company, key, stack.Id, release, FrozenStamp, cancellationToken);
        return key;
    }

    /// <summary>The instant an issue that entered its status <paramref name="days"/> whole days and an hour ago entered it.</summary>
    public DateTimeOffset AgedBy(int days) => now.AddDays(-days).AddHours(-1);

    /// <summary>Two cards in Working, the first carrying the Blocked mark.</summary>
    public async Task<(string Blocked, string Open)> TwoCardsOneBlockedAsync(BoardProject project)
    {
        var blocked = await CardAsync(project, IssueStatusRole.WORKING, "Blocked card");
        var open = await CardAsync(project, IssueStatusRole.WORKING, "Open card");
        await MarkBlockedAsync(blocked);
        return (blocked, open);
    }

    /// <summary>The issue's row set into <paramref name="statusId"/> at the host's clock, past the mover.</summary>
    public Task PutInStatusAsync(string key, Guid statusId) =>
        seed.IssueInStatusRowAsync(company, key, statusId, now, cancellationToken);

    /// <summary>The issue entered its status <paramref name="days"/> whole days and an hour before the host's clock.</summary>
    public async Task AgeAsync(string key, int days)
    {
        var marks = await rows.MarksAsync(company, key, cancellationToken);
        await seed.IssueInStatusRowAsync(company, key, marks.StatusId, now.AddDays(-days).AddHours(-1), cancellationToken);
    }

    /// <summary>The Blocked mark written onto the issue's row by the Member, at the host's clock.</summary>
    public Task MarkBlockedAsync(string key, string reason = "Waiting on the Backend release key") =>
        seed.IssueBlockRowAsync(company, key, reason, people.MemberId, now, cancellationToken);

    /// <summary>The project's workflow as the Manager reads it.</summary>
    public Task<ProjectWorkflow> WorkflowAsync(BoardProject project) =>
        api.Workflows(people.ManagerToken).GetAsync(project.Id, cancellationToken);

    /// <summary>The Manager saves <paramref name="document"/> and it is accepted.</summary>
    public Task<ProjectWorkflow> SaveWorkflowAsync(BoardProject project, ProjectWorkflow document) =>
        api.Workflows(people.ManagerToken).PutAsync(project.Id, document, cancellationToken);

    /// <summary>The Manager removes the move between the statuses holding the two roles.</summary>
    public async Task RemoveMoveAsync(BoardProject project, IssueStatusRole from, IssueStatusRole to)
    {
        var document = await WorkflowAsync(project);
        var edited = document.WithoutMove(await StatusAsync(project, from), await StatusAsync(project, to));
        await SaveWorkflowAsync(project, edited);
    }

    /// <summary>The Manager adds a status "Won't do" of kind <c>DONE</c> with no role, and every move from and to it; answers its id.</summary>
    public async Task<Guid> AddWontDoAsync(BoardProject project)
    {
        var workflows = api.Workflows(people.ManagerToken);
        var before = await WorkflowAsync(project);
        var firstSave = await workflows.PutJsonRawAsync(
            project.Id, before.AsBody([BoardWorkflowEdits.NewStatus("Won't do", IssueStatusKind.DONE)], []), cancellationToken);
        Assert.That(firstSave.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/workflow adding Won't do: {firstSave.Content}");
        var added = ApiClient.Deserialize<ProjectWorkflow>(firstSave);
        var wontDo = added.Statuses.Single(status => status.Name == "Won't do").Id;
        var moves = added.Statuses
            .Where(status => status.Id != wontDo)
            .SelectMany(status => new[] { (status.Id, wontDo), (wontDo, status.Id) })
            .ToList();
        var secondSave = await workflows.PutJsonRawAsync(project.Id, added.AsBody([], moves), cancellationToken);
        Assert.That(secondSave.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/workflow adding Won't do's moves: {secondSave.Content}");
        return wontDo;
    }

    /// <summary>The Manager turns the project's review-to-close on or off.</summary>
    public async Task ReviewToCloseAsync(BoardProject project, bool on)
    {
        var response = await api.Projects(people.ManagerToken).UpdateSettingsRawAsync(
            project.Id,
            new ProjectSettingsUpdate(
                authorMayApproveOwnWork: false,
                editAfterApproval: EditAfterApproval.RETAIN,
                releaseAreaLimit: 9,
                requireApprovedCaseForRun: false,
                requiredPeerReviews: 0,
                reviewEnabledCase: false,
                reviewEnabledDoc: false,
                reviewEnabledIssue: on,
                reviewEnabledPlan: false,
                reviewEnabledSuite: false,
                trackTime: null),
            cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/settings: {response.Content}");
    }

    /// <summary>An active stack of the project that no operation under test makes: a row, so it holds no release, archived when <paramref name="archived"/>.</summary>
    public async Task<Guid> StackRowAsync(BoardProject project, string name, bool archived)
    {
        var position = (int)await stacks.StackCountAsync(company, project.Id, cancellationToken);
        return await seed.StackRowAsync(company, project.Id, name, position, archived ? now.AddDays(-1) : null, cancellationToken);
    }

    /// <summary>The issue's id, for reading what the audit trail holds about it.</summary>
    public Task<Guid> IssueIdAsync(string key) => tracker.IssueIdAsync(company, key, cancellationToken);

    private async Task<BoardStack> ApiStackAsync(Guid project, string name, string firstVersion)
    {
        var created = await api.Stacks(people.ManagerToken).CreateAsync(
            project,
            new CaseBody().With("name", name).With("firstVersion", firstVersion),
            null,
            HttpStatusCode.Created,
            cancellationToken);
        return new BoardStack(created.Id, created.OpenRelease?.Id ?? throw new InvalidOperationException($"stack {name} was created with no open release"));
    }
}
