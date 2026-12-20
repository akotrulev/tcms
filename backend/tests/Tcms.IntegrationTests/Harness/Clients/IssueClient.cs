using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/issues</c> and everything under one issue's key — transitions, comments, watchers, doc links, the agent context — as the
/// bearer of <paramref name="token"/> (<c>string.Empty</c> for anonymous). Plan 026 started it for the member list's agreement with the
/// write side; plan 030 Q1 completed it. Bodies are <see cref="CaseBody"/> where absent and explicit <c>null</c> differ.
/// </summary>
public sealed class IssueClient(ApiClient api, string token)
{
    /// <summary>The id of <paramref name="projectId"/>'s issue type called <paramref name="typeName"/>.</summary>
    public async Task<Guid> TypeIdAsync(Guid projectId, string typeName, CancellationToken cancellationToken)
    {
        var request = Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/workflow"));
        var response = await api.ExecuteAsync(request, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/workflow: {response.Content}");
        var workflow = ApiClient.Deserialize<ProjectWorkflow>(response);
        return workflow.Types.Single(type => type.Name == typeName).Id;
    }

    /// <summary><c>PUT /api/v1/issues/{key}/rank</c>: places the issue before <paramref name="beforeKey"/> in the backlog.</summary>
    public Task<RestResponse> RankBeforeRawAsync(string key, string beforeKey, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/rank", Method.Put).AddJsonBody(new RankInput(null, beforeKey))),
            cancellationToken);

    public Task<RestResponse> CreateRawAsync(IssueProbeDto issue, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/issues", Method.Post).AddJsonBody(issue)), cancellationToken);

    public Task<RestResponse> CreateRawAsync(IssueDraftDto issue, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/issues", Method.Post).AddJsonBody(issue)), cancellationToken);

    public Task<RestResponse> CreateRawAsync(CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest("/api/v1/issues", Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    /// <summary>Files <paramref name="issue"/> and returns its display key, expecting <c>201</c>.</summary>
    public async Task<string> CreateAsync(IssueDraftDto issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var response = await CreateRawAsync(issue, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/issues '{issue.Title}': {response.Content}");
        return ApiClient.Deserialize<Issue>(response).Key;
    }

    /// <summary>Files <paramref name="body"/>, expecting <c>201</c>.</summary>
    public async Task<Issue> CreateAsync(CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(body, null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/issues {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    public Task<RestResponse> ListRawAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var request = new RestRequest("/api/v1/issues").AddQueryParameter("projectId", projectId.ToString("D"));
        foreach (var (name, value) in filters)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<IReadOnlyList<IssueSummary>> ListAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] filters)
    {
        var response = await ListRawAsync(projectId, cancellationToken, filters);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues: {response.Content}");
        return ApiClient.Deserialize<List<IssueSummary>>(response);
    }

    public Task<RestResponse> GetRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}")), cancellationToken);

    public async Task<Issue> GetAsync(string key, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues/{key}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    public Task<RestResponse> UpdateRawAsync(string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<Issue> UpdateAsync(string key, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(key, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PATCH /api/v1/issues/{key} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    /// <summary><c>POST /issues/{key}/release/include</c> (plan 036): the issue's work is in its stack's open release.</summary>
    public Task<RestResponse> IncludeRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/release/include", Method.Post)), cancellationToken);

    public async Task<Issue> IncludeAsync(string key, CancellationToken cancellationToken)
    {
        var response = await IncludeRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/issues/{key}/release/include: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    /// <summary><c>POST /issues/{key}/release/exclude</c> (plan 036): back from "in the release" to targeting it.</summary>
    public Task<RestResponse> ExcludeRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/release/exclude", Method.Post)), cancellationToken);

    public async Task<Issue> ExcludeAsync(string key, CancellationToken cancellationToken)
    {
        var response = await ExcludeRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/issues/{key}/release/exclude: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    /// <summary><c>POST /issues/{key}/block</c> (plan 037): the Blocked mark with a reason; <paramref name="body"/> is sent member by member.</summary>
    public Task<RestResponse> BlockRawAsync(string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/block", Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> BlockRawAsync(string key, string reason, CancellationToken cancellationToken) =>
        BlockRawAsync(key, new CaseBody().With("reason", reason), cancellationToken);

    public async Task<Issue> BlockAsync(string key, string reason, CancellationToken cancellationToken)
    {
        var response = await BlockRawAsync(key, reason, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/issues/{key}/block: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    /// <summary><c>POST /issues/{key}/unblock</c> (plan 037): no body.</summary>
    public Task<RestResponse> UnblockRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/unblock", Method.Post)), cancellationToken);

    public async Task<Issue> UnblockAsync(string key, CancellationToken cancellationToken)
    {
        var response = await UnblockRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/issues/{key}/unblock: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    /// <summary><c>PUT /issues/{key}/test-cases</c>: the cases that prove the story, replacing what it had.</summary>
    public Task<RestResponse> ReplaceTestCasesRawAsync(string key, IReadOnlyList<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        var body = new CaseBody().With("caseIds", caseIds.Select(id => id.ToString("D")).ToArray());
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/test-cases", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> DeleteRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}", Method.Delete)), cancellationToken);

    /// <summary><c>GET /issues/search</c>; a null <paramref name="limit"/> is left off the request, which is what the server caps at 20.</summary>
    public Task<RestResponse> SearchRawAsync(string query, int? limit, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/issues/search").AddQueryParameter("q", query);
        if (limit is { } most)
        {
            request.AddQueryParameter("limit", most.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<IReadOnlyList<IssueSearchHit>> SearchAsync(string query, int? limit, CancellationToken cancellationToken)
    {
        var response = await SearchRawAsync(query, limit, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues/search?q={query}: {response.Content}");
        return ApiClient.Deserialize<List<IssueSearchHit>>(response);
    }

    public Task<RestResponse> TransitionRawAsync(string key, Guid statusId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/transitions", Method.Post)
                .AddStringBody(new CaseBody().With("statusId", statusId).ToJson(), ContentType.Json)),
            cancellationToken);

    public async Task<Issue> TransitionAsync(string key, Guid statusId, CancellationToken cancellationToken)
    {
        var response = await TransitionRawAsync(key, statusId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/issues/{key}/transitions: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    public Task<RestResponse> CommentsRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/comments")), cancellationToken);

    public async Task<IReadOnlyList<IssueComment>> CommentsAsync(string key, CancellationToken cancellationToken)
    {
        var response = await CommentsRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues/{key}/comments: {response.Content}");
        return ApiClient.Deserialize<List<IssueComment>>(response);
    }

    public Task<RestResponse> CommentRawAsync(string key, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/comments", Method.Post)
                .AddStringBody(new CaseBody().With("body", body).ToJson(), ContentType.Json)),
            cancellationToken);

    public async Task<IssueComment> CommentAsync(string key, string body, CancellationToken cancellationToken)
    {
        var response = await CommentRawAsync(key, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/issues/{key}/comments: {response.Content}");
        return ApiClient.Deserialize<IssueComment>(response);
    }

    public Task<RestResponse> EditCommentRawAsync(string key, Guid commentId, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/comments/{commentId:D}", Method.Patch)
                .AddStringBody(new CaseBody().With("body", body).ToJson(), ContentType.Json)),
            cancellationToken);

    public async Task<IssueComment> EditCommentAsync(string key, Guid commentId, string body, CancellationToken cancellationToken)
    {
        var response = await EditCommentRawAsync(key, commentId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PATCH /api/v1/issues/{key}/comments/{commentId}: {response.Content}");
        return ApiClient.Deserialize<IssueComment>(response);
    }

    public Task<RestResponse> DeleteCommentRawAsync(string key, Guid commentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/comments/{commentId:D}", Method.Delete)), cancellationToken);

    public Task<RestResponse> WatchRawAsync(string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/watchers", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    /// <summary>Sets the caller's star, expecting <c>200</c> and the watchers as they are after it.</summary>
    public async Task<IReadOnlyList<UserRef>> WatchAsync(string key, bool watching, CancellationToken cancellationToken)
    {
        var response = await WatchRawAsync(key, new CaseBody().With("watching", watching), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/issues/{key}/watchers: {response.Content}");
        return ApiClient.Deserialize<List<UserRef>>(response);
    }

    public Task<RestResponse> DocLinksRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/doc-links")), cancellationToken);

    public async Task<IReadOnlyList<IssueDocLink>> DocLinksAsync(string key, CancellationToken cancellationToken)
    {
        var response = await DocLinksRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues/{key}/doc-links: {response.Content}");
        return ApiClient.Deserialize<List<IssueDocLink>>(response);
    }

    public Task<RestResponse> AgentContextRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/agent-context")), cancellationToken);

    public async Task<AgentTaskContext> AgentContextAsync(string key, CancellationToken cancellationToken)
    {
        var response = await AgentContextRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/issues/{key}/agent-context: {response.Content}");
        return ApiClient.Deserialize<AgentTaskContext>(response);
    }

    /// <summary>The status of creating one issue assigned to each of <paramref name="assigneeIds"/>, by assignee.</summary>
    public async Task<IReadOnlyDictionary<Guid, HttpStatusCode>> CreateAssignedToEachAsync(
        Guid projectId, Guid typeId, IEnumerable<Guid> assigneeIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assigneeIds);
        var statuses = new Dictionary<Guid, HttpStatusCode>();
        foreach (var assigneeId in assigneeIds)
        {
            var response = await CreateRawAsync(
                new IssueProbeDto { ProjectId = projectId, TypeId = typeId, Title = "Assignment probe", AssigneeId = assigneeId },
                cancellationToken);
            statuses[assigneeId] = response.StatusCode;
        }

        return statuses;
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
