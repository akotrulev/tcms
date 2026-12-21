using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// What every pull request test arranges and does through the product's own surfaces (plan 038 Q1): a repository row and its connection made by the
/// Manager, a delivery built, signed over the exact bytes and posted with no bearer token, the outbox drained, an issue put in a status by a person.
/// Moves happen only on a drain: a post alone moves nothing (TP-024).
/// </summary>
public sealed class PullRequestFlow(
    ApiClient api,
    BoardWorld world,
    BoardStage stage,
    PullRequestProbe pulls,
    BoardProbe board,
    Seed seed,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    public GithubConnectionClient Connections(string token) => new(api, token);

    public GithubDeliveryClient Deliveries => new(api);

    /// <summary>A repository of <paramref name="project"/> (stack <paramref name="stackId"/> when given) connected by Acme's Manager.</summary>
    public Task<Hook> ConnectAsync(BoardProject project, string fullName, Guid? stackId = null) =>
        ConnectAsync(world.Company, world.Manager.Token, project.Id, fullName, stackId);

    public async Task<Hook> ConnectAsync(Guid company, string managerToken, Guid projectId, string fullName, Guid? stackId = null)
    {
        var repository = await seed.RepositoryRowAsync(company, projectId, fullName.Replace('/', '-'), stackId, cancellationToken);
        return await ConnectRepositoryAsync(company, managerToken, projectId, repository, fullName);
    }

    /// <summary>The Manager connects an existing repository: <c>201</c>, and the address and secret as shown.</summary>
    public async Task<Hook> ConnectRepositoryAsync(Guid company, string managerToken, Guid projectId, Guid repository, string fullName)
    {
        var shown = await Connections(managerToken).ConnectAsync(projectId, repository, HttpStatusCode.Created, cancellationToken);
        var path = new Uri(shown.Connection.HookUrl).AbsolutePath;
        return new Hook(Guid.Parse(path.Split('/')[^1]), repository, projectId, company, path, shown.Secret, fullName, managerToken);
    }

    /// <summary>The repository's default branch set as the Manager would, through the repository endpoint.</summary>
    public async Task SetDefaultBranchAsync(Hook hook, string branch)
    {
        var repositories = api.ProjectRepositories(hook.ManagerToken);
        var current = (await repositories.ListAsync(hook.ProjectId, cancellationToken)).Single(repository => repository.Id == hook.RepositoryId);
        await repositories.EditAsync(
            hook.ProjectId,
            hook.RepositoryId,
            new ProjectRepositoryInput(current.BuildCommand, branch, current.Name, current.StackId, current.Subdirectory, current.Url),
            HttpStatusCode.OK,
            cancellationToken);
    }

    /// <summary>The rotation: the Manager connects again and the new secret is shown; the address stays.</summary>
    public async Task<Hook> RotateAsync(Hook hook)
    {
        var shown = await Connections(hook.ManagerToken).ConnectAsync(hook.ProjectId, hook.RepositoryId, HttpStatusCode.OK, cancellationToken);
        return hook with { Secret = shown.Secret };
    }

    public Task<RestResponse> SendAsync(Hook hook, PullRequestPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return SendEventAsync(hook, "pull_request", payload.ToJson());
    }

    /// <summary>A body signed under the hook's own secret and posted as <c>application/json</c>.</summary>
    public Task<RestResponse> SendEventAsync(Hook hook, string eventName, string body) =>
        Deliveries.PostRawAsync(hook.Path, eventName, body, DeliverySignature.Of(hook.Secret, body), "application/json", cancellationToken);

    /// <summary>A body with the signature header, content type and extra headers a test chooses.</summary>
    public Task<RestResponse> SendRawAsync(
        Hook hook, string eventName, string body, string? signature, string? contentType, params (string Name, string Value)[] extraHeaders) =>
        Deliveries.PostRawAsync(hook.Path, eventName, body, signature, contentType, cancellationToken, extraHeaders);

    public Task<RestResponse> PingAsync(Hook hook) =>
        SendEventAsync(hook, "ping", "{\"zen\":\"Keep it logically awesome.\",\"repository\":{\"full_name\":\"" + hook.FullName + "\"}}");

    /// <summary>One delivery, which must be accepted (<c>202</c>); nothing has moved yet.</summary>
    public async Task<RestResponse> QueueAsync(Hook hook, PullRequestPayload payload)
    {
        var response = await SendAsync(hook, payload);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), $"POST {hook.Path} {payload.Action} #{payload.Number}: {response.Content}");
        return response;
    }

    /// <summary>Each delivery posted in turn and accepted, then one drain of the hook's company.</summary>
    public async Task QueueAllThenDrainAsync(Hook hook, params PullRequestPayload[] payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);
        foreach (var payload in payloads)
        {
            await QueueAsync(hook, payload);
        }

        await DrainAsync(hook);
    }

    /// <summary>The delivery posted and accepted, then the hook's company drained: the card has moved or not.</summary>
    public async Task DeliverAsync(Hook hook, PullRequestPayload payload)
    {
        await QueueAsync(hook, payload);
        await DrainAsync(hook);
    }

    /// <summary>Each delivery in turn, each followed by its own drain.</summary>
    public async Task DeliverAllAsync(Hook hook, params PullRequestPayload[] payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);
        foreach (var payload in payloads)
        {
            await DeliverAsync(hook, payload);
        }
    }

    public Task DrainAsync(Hook hook) => OutboxDrain.CompanyAsync(hook.CompanyId, cancellationToken);

    public Task DrainAcmeAsync() => OutboxDrain.CompanyAsync(world.Company, cancellationToken);

    public Task<Issue> ReadAsync(string key) => api.Issues(world.Manager.Token).GetAsync(key, cancellationToken);

    public Task<IssueMarks> MarksAsync(string key) => board.MarksAsync(world.Company, key, cancellationToken);

    public async Task<long> InReleaseAsync(Guid release) => await board.IncludedInAsync(world.Company, release, cancellationToken);

    /// <summary>A task of <paramref name="project"/> assigned to Milo and put in the status called <paramref name="statusName"/> by a person.</summary>
    public async Task<string> TaskInAsync(BoardProject project, string statusName, string title = "Card", bool assigned = true, string typeName = "Task")
    {
        var key = assigned
            ? await stage.CreateAsync(project, typeName, title, ("assigneeId", world.Member.Id))
            : await stage.CreateAsync(project, typeName, title);
        await seed.MoveIssueRowAsync(world.Company, project.Id, key, statusName, cancellationToken);
        return key;
    }

    /// <summary>A task in status Done and in <paramref name="stack"/>'s open release, as dropping it on In release leaves it.</summary>
    public Task<string> TaskDoneInReleaseAsync(BoardProject project, BoardStack stack, string title = "Card") =>
        stage.CardAsync(project, IssueStatusRole.DONE, title, stack, Placement.Included, world.Member.Id);

    /// <summary>A person drops the card on In release: status Done, <paramref name="stack"/> and its open release, the work included now.</summary>
    public async Task PersonDropsIntoReleaseAsync(BoardProject project, string key, BoardStack stack)
    {
        await seed.MoveIssueRowAsync(world.Company, project.Id, key, "Done", cancellationToken);
        await seed.PlaceIssueRowAsync(world.Company, key, stack.Id, stack.OpenRelease, now, cancellationToken);
    }

    /// <summary>The card targets <paramref name="stack"/>'s open release without being in it, as it stands after leaving In release.</summary>
    public Task PersonTargetsAsync(string key, BoardStack stack) =>
        seed.PlaceIssueRowAsync(world.Company, key, stack.Id, stack.OpenRelease, null, cancellationToken);

    /// <summary>The person moves the card, as a transition by Milo would leave it, past the mover.</summary>
    public Task PersonMovesAsync(BoardProject project, string key, string statusName) =>
        seed.MoveIssueRowAsync(world.Company, project.Id, key, statusName, cancellationToken);

    /// <summary>Milo moves the card through the board into the column of <paramref name="role"/>.</summary>
    public async Task<RestResponse> MemberDropsAsync(BoardProject project, string key, IssueStatusRole role) =>
        await (await stage.MovesAsync(project, world.Member.Token)).ByBoardAsync(key, role);

    /// <summary>An assistant of <paramref name="owner"/> reaching what the owner reaches.</summary>
    public async Task<BoardActor> AssistantOfAsync(BoardActor owner, string name)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var issued = await api.Assistants(owner.Token).ConnectAsync(new AssistantInput(name, null), HttpStatusCode.Created, cancellationToken);
        return new BoardActor(owner.Id, issued.Secret);
    }

    /// <summary>Delivers a pull request into the state <paramref name="state"/> (<c>DRAFT</c>, <c>OPEN</c>, <c>CLOSED</c> or <c>MERGED</c>) the way GitHub would, from its first event.</summary>
    public async Task InStateAsync(Hook hook, int number, string title, string state, int firstMinute)
    {
        switch (state)
        {
            case "DRAFT":
                await DeliverAsync(hook, hook.Draft(number, title, firstMinute));
                break;
            case "OPEN":
                await DeliverAsync(hook, hook.Opened(number, title, firstMinute));
                break;
            case "CLOSED":
                await DeliverAsync(hook, hook.Opened(number, title, firstMinute));
                await DeliverAsync(hook, hook.Closed(number, title, firstMinute + 1));
                break;
            case "MERGED":
                await DeliverAsync(hook, hook.Opened(number, title, firstMinute));
                await DeliverAsync(hook, hook.Merged(number, title, firstMinute + 1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "No such pull request state.");
        }
    }

    /// <summary>The version of the release with this id, or null for none.</summary>
    public async Task<string?> VersionOfAsync(Guid? releaseId) =>
        releaseId is { } release ? await pulls.ReleaseVersionAsync(world.Company, release, cancellationToken) : null;

    public Task<IReadOnlyList<StoredLink>> LinksAsync(string key) => pulls.LinksAsync(world.Company, key, cancellationToken);
}
