using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/plans</c>: create, read, rename, re-scope and the status ladder whose moves open and
/// close a plan's review (plan 026 Q6), and the list, the member-by-member writes, delete, clone and archive the plan
/// tests drive (plan 028 Q1). Plan 028 B2 and B3 port these endpoints.
/// </summary>
public sealed class PlanClient(ApiClient api, string token)
{
    public Task<RestResponse> CreateRawAsync(Guid projectId, PlanDraftDto input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans", Method.Post).AddStringBody(Json(input), ContentType.Json)),
            cancellationToken);

    public async Task<TestPlan> CreateAsync(Guid projectId, PlanDraftDto input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/plans '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    public async Task<TestPlan> GetAsync(Guid projectId, Guid planId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/plans/{planId}: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    public Task<RestResponse> RenameRawAsync(Guid projectId, Guid planId, PlanRenameDto input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}", Method.Patch).AddStringBody(Json(input), ContentType.Json)),
            cancellationToken);

    public async Task<TestPlan> RenameAsync(Guid projectId, Guid planId, PlanRenameDto input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await RenameRawAsync(projectId, planId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/projects/{projectId}/plans/{planId}: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    /// <summary><c>PATCH …/plans/{planId}</c> with <c>If-Match</c> set to <paramref name="lockVersion"/>.</summary>
    public Task<RestResponse> RescopeRawAsync(
        Guid projectId, Guid planId, PlanScopeDto input, long lockVersion, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}", Method.Patch)
                .AddHeader("If-Match", $"\"{lockVersion}\"")
                .AddStringBody(Json(input), ContentType.Json)),
            cancellationToken);

    public async Task<TestPlan> RescopeAsync(
        Guid projectId, Guid planId, PlanScopeDto input, long lockVersion, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await RescopeRawAsync(projectId, planId, input, lockVersion, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/projects/{projectId}/plans/{planId} (scope): {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid planId, PlanStatusInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}/status", Method.Put).AddStringBody(Json(input), ContentType.Json)),
            cancellationToken);

    public async Task<TestPlan> SetStatusAsync(
        Guid projectId, Guid planId, PlanStatusInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await SetStatusRawAsync(projectId, planId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/plans/{planId}/status {input.Status}: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    /// <summary><c>GET /projects/{projectId}/plans</c>; <paramref name="includeArchived"/> sends <c>?archived=true</c>.</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, bool includeArchived, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/plans");
        return api.ExecuteAsync(Authorized(includeArchived ? request.AddQueryParameter("archived", "true") : request), cancellationToken);
    }

    public async Task<IReadOnlyList<TestPlan>> ListAsync(
        Guid projectId, bool includeArchived, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, includeArchived, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/plans: {response.Content}");
        return ApiClient.Deserialize<List<TestPlan>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}")), cancellationToken);

    /// <summary><c>POST /projects/{projectId}/plans</c> with <paramref name="body"/> as written, and the key header when there is one.</summary>
    public Task<RestResponse> CreateJsonRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/plans", Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<TestPlan> CreateJsonAsync(
        Guid projectId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateJsonRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/plans: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    /// <summary><c>PATCH …/plans/{planId}</c> with <paramref name="body"/> as written and <paramref name="ifMatch"/> as the header's text.</summary>
    public Task<RestResponse> UpdateJsonRawAsync(
        Guid projectId, Guid planId, CaseBody body, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(Authorized(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch)), cancellationToken);
    }

    public async Task<TestPlan> UpdateJsonAsync(
        Guid projectId, Guid planId, CaseBody body, string? ifMatch, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateJsonRawAsync(projectId, planId, body, ifMatch, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/projects/{projectId}/plans/{planId}: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}", Method.Delete)), cancellationToken);

    public Task<RestResponse> CloneRawAsync(
        Guid projectId, Guid planId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}/clone", Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<TestPlan> CloneAsync(
        Guid projectId, Guid planId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CloneRawAsync(projectId, planId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/plans/{planId}/clone: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    /// <summary><c>PUT …/status</c> with a body written by hand, for a status outside the vocabulary.</summary>
    public Task<RestResponse> SetStatusJsonRawAsync(Guid projectId, Guid planId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}/status", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> SetArchivedRawAsync(Guid projectId, Guid planId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}/archive", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<TestPlan> SetArchivedAsync(
        Guid projectId, Guid planId, bool archived, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await SetArchivedRawAsync(projectId, planId, PlanBodies.Archived(archived), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/plans/{planId}/archive: {response.Content}");
        return ApiClient.Deserialize<TestPlan>(response);
    }

    /// <summary><c>GET …/plans/{planId}/statistics</c>, with <c>?aggregation=</c> when one is named (plan 028 B7).</summary>
    public Task<RestResponse> StatisticsRawAsync(Guid projectId, Guid planId, string? aggregation, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/plans/{planId:D}/statistics");
        return api.ExecuteAsync(
            Authorized(aggregation is null ? request : request.AddQueryParameter("aggregation", aggregation)), cancellationToken);
    }

    public async Task<PlanStatistics> StatisticsAsync(
        Guid projectId, Guid planId, string? aggregation, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await StatisticsRawAsync(projectId, planId, aggregation, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"GET /api/v1/projects/{projectId}/plans/{planId}/statistics?aggregation={aggregation}: {response.Content}");
        return ApiClient.Deserialize<PlanStatistics>(response);
    }

    public Task<RestResponse> DocumentRawAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Document(projectId, planId))), cancellationToken);

    /// <summary>The page that is the plan's document; the read must answer <c>200</c> (plan 029 Q1).</summary>
    public async Task<DocPage> DocumentAsync(Guid projectId, Guid planId, CancellationToken cancellationToken)
    {
        var response = await DocumentRawAsync(projectId, planId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/plans/{planId}/document: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    public Task<RestResponse> LinkDocumentRawAsync(Guid projectId, Guid planId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Document(projectId, planId), Method.Put).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
    }

    public Task<RestResponse> UnlinkDocumentRawAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Document(projectId, planId), Method.Delete)), cancellationToken);

    private static string Document(Guid projectId, Guid planId) => $"/api/v1/projects/{projectId:D}/plans/{planId:D}/document";

    private static string Json<T>(T body) => JsonSerializer.Serialize(body, TcmsJson.Options);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
