using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The seven stack operations of a project, as the bearer of <paramref name="token"/> (<c>string.Empty</c> for anonymous; plan 036 Q1).
/// Bodies are <see cref="CaseBody"/> where an absent member and a sent one differ; every operation has a raw overload and a typed one.
/// </summary>
public sealed class StackClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, bool includeArchived, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/stacks");
        return api.ExecuteAsync(Authorized(includeArchived ? request.AddQueryParameter("includeArchived", "true") : request), cancellationToken);
    }

    public async Task<IReadOnlyList<Stack>> ListAsync(Guid projectId, bool includeArchived, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, includeArchived, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/stacks: {response.Content}");
        return ApiClient.Deserialize<List<Stack>>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/stacks", Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<Stack> CreateAsync(
        Guid projectId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/stacks {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<Stack>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid stackId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/stacks/{stackId:D}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<Stack> UpdateAsync(Guid stackId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(stackId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/stacks/{stackId} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<Stack>(response);
    }

    public Task<RestResponse> ReorderRawAsync(Guid projectId, IReadOnlyList<Guid> stackIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stackIds);
        var body = new CaseBody().With("stackIds", stackIds.Select(id => id.ToString("D")).ToArray());
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/stacks/order", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> ArchiveRawAsync(Guid stackId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/stacks/{stackId:D}/archive", Method.Post)), cancellationToken);

    public async Task<Stack> ArchiveAsync(Guid stackId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ArchiveRawAsync(stackId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/stacks/{stackId}/archive: {response.Content}");
        return ApiClient.Deserialize<Stack>(response);
    }

    public Task<RestResponse> UnarchiveRawAsync(Guid stackId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/stacks/{stackId:D}/unarchive", Method.Post)), cancellationToken);

    public async Task<Stack> UnarchiveAsync(Guid stackId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UnarchiveRawAsync(stackId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/stacks/{stackId}/unarchive: {response.Content}");
        return ApiClient.Deserialize<Stack>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid stackId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/stacks/{stackId:D}", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
