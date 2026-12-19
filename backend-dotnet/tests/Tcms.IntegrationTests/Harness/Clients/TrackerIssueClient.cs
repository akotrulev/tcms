using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/tracker/issues</c>: search, file and look up, as the caller, raw (plan 029 Q3).</summary>
public sealed class TrackerIssueClient(ApiClient api, string token)
{
    /// <summary><c>GET …/tracker/issues</c>; a null argument is a parameter not sent.</summary>
    public Task<RestResponse> SearchRawAsync(Guid projectId, string? query, Guid? bindingId, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Issues(projectId));
        if (query is not null)
        {
            request.AddQueryParameter("q", query);
        }

        return SendAsync(Narrowed(request, bindingId), cancellationToken);
    }

    public Task<RestResponse> LookupRawAsync(Guid projectId, string issueId, Guid? bindingId, CancellationToken cancellationToken) =>
        SendAsync(Narrowed(new RestRequest($"{Issues(projectId)}/{Uri.EscapeDataString(issueId)}"), bindingId), cancellationToken);

    /// <summary><c>POST …/tracker/issues</c>, with the <c>Idempotency-Key</c> header when there is one.</summary>
    public Task<RestResponse> FileRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Issues(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey), cancellationToken);
    }

    private static string Issues(Guid projectId) => $"/api/v1/projects/{projectId:D}/tracker/issues";

    private static RestRequest Narrowed(RestRequest request, Guid? bindingId) =>
        bindingId is null ? request : request.AddQueryParameter("bindingId", bindingId.Value.ToString("D"));

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
