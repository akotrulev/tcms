using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>POST /api/v1/projects/{projectId}/feature-imports</c> (plan 027 Q5): the plan of a folder of <c>.feature</c> files, applied or not. Plan 027 B7 ports it.</summary>
public sealed class FeatureImportClient(ApiClient api, string token)
{
    /// <summary>The request <paramref name="body"/> as written: the Java tests send <c>suiteId: null</c> and an empty file list, which a typed request cannot spell.</summary>
    public Task<RestResponse> ImportRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(
                new RestRequest($"/api/v1/projects/{projectId:D}/feature-imports", Method.Post)
                    .AddStringBody(body?.ToJson() ?? throw new ArgumentNullException(nameof(body)), ContentType.Json)),
            cancellationToken);

    public async Task<FeatureImportPlan> ImportAsync(Guid projectId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ImportRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/feature-imports: {response.Content}");
        return ApiClient.Deserialize<FeatureImportPlan>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
