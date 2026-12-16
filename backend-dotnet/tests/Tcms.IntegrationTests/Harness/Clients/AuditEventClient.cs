using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The audit trail, company-wide (<c>/api/v1/audit-events</c>) or one project's
/// (<c>/api/v1/projects/{projectId}/audit-events</c>), as the bearer of <paramref name="token"/>. Each filter is a
/// query value, sent once.
/// </summary>
public sealed class AuditEventClient(ApiClient api, string token)
{
    public Task<RestResponse> CompanyTrailRawAsync(AuditTrailQuery query, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Filtered(new RestRequest("/api/v1/audit-events"), query), cancellationToken);

    public async Task<AuditEventPageDto> CompanyTrailAsync(AuditTrailQuery query, CancellationToken cancellationToken)
    {
        var response = await CompanyTrailRawAsync(query, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/audit-events {query}: {response.Content}");
        return ApiClient.Deserialize<AuditEventPageDto>(response);
    }

    public Task<RestResponse> ProjectTrailRawAsync(Guid projectId, AuditTrailQuery query, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Filtered(new RestRequest($"/api/v1/projects/{projectId:D}/audit-events"), query), cancellationToken);

    public async Task<AuditEventPageDto> ProjectTrailAsync(Guid projectId, AuditTrailQuery query, CancellationToken cancellationToken)
    {
        var response = await ProjectTrailRawAsync(projectId, query, cancellationToken);
        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/audit-events {query}: {response.Content}");
        return ApiClient.Deserialize<AuditEventPageDto>(response);
    }

    private RestRequest Filtered(RestRequest request, AuditTrailQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        request.AddHeader("Authorization", $"Bearer {token}");
        foreach (var (name, value) in query.Parameters())
        {
            request.AddQueryParameter(name, value);
        }

        return request;
    }
}
