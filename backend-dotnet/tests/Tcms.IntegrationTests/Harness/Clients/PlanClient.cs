using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/plans</c>, as far as the review tests drive it (plan 026 Q6): create, read, rename,
/// re-scope and the status ladder whose moves open and close a plan's review. Plan 028 ports these endpoints.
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

    private static string Json<T>(T body) => JsonSerializer.Serialize(body, TcmsJson.Options);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
