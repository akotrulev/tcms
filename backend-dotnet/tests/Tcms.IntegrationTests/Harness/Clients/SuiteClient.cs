using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>PUT /api/v1/projects/{projectId}/suites/{suiteId}/status</c>, the suite's ladder, whose moves open and close a
/// suite's review (plan 026 Q6). Plan 027 ports it.
/// </summary>
public sealed class SuiteClient(ApiClient api, string token)
{
    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid suiteId, SuiteStatusInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/suites/{suiteId:D}/status", Method.Put)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<Suite> SetStatusAsync(
        Guid projectId, Guid suiteId, SuiteStatusInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await SetStatusRawAsync(projectId, suiteId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/suites/{suiteId}/status {input.Status}: {response.Content}");
        return ApiClient.Deserialize<Suite>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
