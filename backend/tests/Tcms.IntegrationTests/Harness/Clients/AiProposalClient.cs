using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/ai-proposals</c> (plan 027 Q6): file, queue, read, accept and reject. A filed body is the text the test wrote, because a proposal is
/// stored unvalidated and the tests send fragments and drifted payloads; a proposal reads back as <see cref="AiProposalDto"/>, whose case is the fragment as filed.
/// The token is a session or an agent's API token: both are a bearer. Plan 027 B5 ports it.
/// </summary>
public sealed class AiProposalClient(ApiClient api, string token)
{
    /// <summary><c>POST …/ai-proposals</c> with <paramref name="body"/> as written, carrying <paramref name="idempotencyKey"/> when there is one.</summary>
    public Task<RestResponse> FileRawAsync(Guid projectId, string body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals", Method.Post).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<AiProposalDto> FileAsync(
        Guid projectId, string body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await FileRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/ai-proposals: {response.Content}");
        return ApiClient.Deserialize<AiProposalDto>(response);
    }

    /// <summary><c>GET …/ai-proposals</c>, filtered to <paramref name="status"/> when there is one.</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, string? status, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals");
        return api.ExecuteAsync(Authorized(status is null ? request : request.AddQueryParameter("status", status)), cancellationToken);
    }

    public async Task<AiProposalPageDto> ListAsync(Guid projectId, string? status, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, status, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/ai-proposals: {response.Content}");
        return ApiClient.Deserialize<AiProposalPageDto>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid proposalId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals/{proposalId:D}")), cancellationToken);

    public async Task<AiProposalDto> GetAsync(Guid projectId, Guid proposalId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, proposalId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/ai-proposals/{proposalId}: {response.Content}");
        return ApiClient.Deserialize<AiProposalDto>(response);
    }

    public Task<RestResponse> AcceptRawAsync(Guid projectId, Guid proposalId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals/{proposalId:D}/accept", Method.Post)), cancellationToken);

    /// <summary>Accepts and returns the case the proposal became.</summary>
    public async Task<TestCase> AcceptAsync(Guid projectId, Guid proposalId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await AcceptRawAsync(projectId, proposalId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/ai-proposals/{proposalId}/accept: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    /// <summary><c>POST …/reject</c> with <paramref name="body"/> as written, none when it is null: a reject may carry no body at all.</summary>
    public Task<RestResponse> RejectRawAsync(Guid projectId, Guid proposalId, string? body, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals/{proposalId:D}/reject", Method.Post);
        return api.ExecuteAsync(Authorized(body is null ? request : request.AddStringBody(body, ContentType.Json)), cancellationToken);
    }

    public async Task<AiProposalDto> RejectAsync(
        Guid projectId, Guid proposalId, string? body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await RejectRawAsync(projectId, proposalId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/ai-proposals/{proposalId}/reject: {response.Content}");
        return ApiClient.Deserialize<AiProposalDto>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
