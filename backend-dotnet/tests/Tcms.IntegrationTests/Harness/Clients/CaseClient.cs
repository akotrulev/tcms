using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>POST /api/v1/projects/{projectId}/cases/bulk</c>, the path a case's status takes, and with it the case's review
/// (plan 026 Q6). Plan 027 ports it.
/// </summary>
public sealed class CaseClient(ApiClient api, string token)
{
    public Task<RestResponse> BulkRawAsync(Guid projectId, BulkOperation operation, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/bulk", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(operation, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<BulkResult> BulkAsync(Guid projectId, BulkOperation operation, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var response = await BulkRawAsync(projectId, operation, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/cases/bulk {operation.Action}: {response.Content}");
        return ApiClient.Deserialize<BulkResult>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
