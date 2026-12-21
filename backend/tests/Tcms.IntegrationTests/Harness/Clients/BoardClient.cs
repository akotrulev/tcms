using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The board reads that carry <c>allowedTransitions</c>: a project's boards, one board's cards, and the person's own
/// <c>GET /board</c> (plan 030 Q1, for the review-to-close tests), the board configuration, coverage and backlog (Q2), and the personal and team boards with their annotations (Q3).
/// </summary>
public sealed class BoardClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/boards")), cancellationToken);

    public async Task<IReadOnlyList<BoardSummary>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/boards: {response.Content}");
        return ApiClient.Deserialize<List<BoardSummary>>(response);
    }

    public async Task<BoardContents> CardsAsync(Guid boardId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/boards/{boardId:D}/cards")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/boards/{boardId}/cards: {response.Content}");
        return ApiClient.Deserialize<BoardContents>(response);
    }

    /// <summary><c>GET /boards/{boardId}/cards</c>, with <c>blocked</c> when <paramref name="query"/> names it (plan 037).</summary>
    public Task<RestResponse> CardsRawAsync(Guid boardId, BoardQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest($"/api/v1/boards/{boardId:D}/cards");
        if (query.Blocked is { } blocked)
        {
            request.AddQueryParameter("blocked", blocked ? "true" : "false");
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<BoardContents> CardsAsync(Guid boardId, BoardQuery query, CancellationToken cancellationToken)
    {
        var response = await CardsRawAsync(boardId, query, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/boards/{boardId}/cards {query}: {response.Content}");
        return ApiClient.Deserialize<BoardContents>(response);
    }

    public Task<RestResponse> CardsRawAsync(Guid boardId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/boards/{boardId:D}/cards")), cancellationToken);

    /// <summary><c>POST /boards/{boardId}/cards/{key}/move</c> (plan 037 Q1): the HTTP move, which carries <c>stackId</c> where the in-process <c>BoardFlow.MoveAsync</c> cannot.</summary>
    public Task<RestResponse> MoveRawAsync(Guid boardId, string key, Guid toColumnId, Guid? stackId, CancellationToken cancellationToken)
    {
        var body = new CaseBody().With("toColumnId", toColumnId);
        return MoveRawAsync(boardId, key, stackId is { } stack ? body.With("stackId", stack) : body, cancellationToken);
    }

    public Task<RestResponse> MoveRawAsync(Guid boardId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/boards/{boardId:D}/cards/{key}/move", Method.Post)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<CardMoveResult> MoveAsync(
        Guid boardId, string key, Guid toColumnId, Guid? stackId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await MoveRawAsync(boardId, key, toColumnId, stackId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/boards/{boardId}/cards/{key}/move: {response.Content}");
        return ApiClient.Deserialize<CardMoveResult>(response);
    }

    /// <summary><c>PATCH /boards/{boardId}</c>, expecting <c>200</c>.</summary>
    public async Task<Board> UpdateAsync(Guid boardId, BoardInput input, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(boardId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PATCH /api/v1/boards/{boardId}: {response.Content}");
        return ApiClient.Deserialize<Board>(response);
    }

    /// <summary><c>GET /board?projectId=</c>: the caller's own cards in one project.</summary>
    public async Task<IReadOnlyList<BoardCard>> MineAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/board").AddQueryParameter("projectId", projectId.ToString("D"))), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/board?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<List<BoardCard>>(response);
    }

    public Task<RestResponse> ReadRawAsync(BoardQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest("/api/v1/board");
        if (query.ProjectId is { } projectId)
        {
            request.AddQueryParameter("projectId", projectId.ToString("D"));
        }

        if (query.TeamId is { } teamId)
        {
            request.AddQueryParameter("teamId", teamId.ToString("D"));
        }

        if (query.Mine is { } mine)
        {
            request.AddQueryParameter("mine", mine ? "true" : "false");
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<IReadOnlyList<BoardCard>> ReadAsync(BoardQuery query, CancellationToken cancellationToken)
    {
        var response = await ReadRawAsync(query, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/board {query}: {response.Content}");
        return ApiClient.Deserialize<List<BoardCard>>(response);
    }

    /// <summary><c>PUT /board/annotations/ISSUE/{id}</c>: the caller's own note on a card, member by member.</summary>
    public Task<RestResponse> AnnotateIssueRawAsync(Guid issueId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/board/annotations/ISSUE/{issueId:D}", Method.Put)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<CardAnnotation> AnnotateIssueAsync(Guid issueId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await AnnotateIssueRawAsync(issueId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/board/annotations/ISSUE/{issueId}: {response.Content}");
        return ApiClient.Deserialize<CardAnnotation>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid boardId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/boards/{boardId:D}")), cancellationToken);

    public async Task<Board> GetAsync(Guid boardId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(boardId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/boards/{boardId}: {response.Content}");
        return ApiClient.Deserialize<Board>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, BoardInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/boards", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<Board> CreateAsync(Guid projectId, BoardInput input, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/projects/{projectId}/boards: {response.Content}");
        return ApiClient.Deserialize<Board>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid boardId, BoardInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/boards/{boardId:D}", Method.Patch)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public Task<RestResponse> DeleteRawAsync(Guid boardId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/boards/{boardId:D}", Method.Delete)), cancellationToken);

    public Task<RestResponse> CoverageRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/boards/coverage")), cancellationToken);

    public async Task<BoardCoverage> CoverageAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await CoverageRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/boards/coverage: {response.Content}");
        return ApiClient.Deserialize<BoardCoverage>(response);
    }

    /// <summary><c>GET /projects/{projectId}/backlog</c> with the query parameters as given.</summary>
    public Task<RestResponse> BacklogRawAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/backlog");
        foreach (var (name, value) in filters)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
