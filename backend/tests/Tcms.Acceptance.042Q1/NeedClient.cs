using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// <c>addIssueNeed</c> and <c>removeIssueNeed</c> as the bearer of <paramref name="token"/>. Each has a raw call and a typed one that
/// expects <c>200</c> and answers the issue detail of the needing issue.
/// </summary>
public sealed class NeedClient(ApiClient api, string token)
{
    public Task<RestResponse> AddRawAsync(string key, string needsKey, CancellationToken cancellationToken) =>
        SendAsync(Method.Put, key, needsKey, cancellationToken);

    public Task<RestResponse> RemoveRawAsync(string key, string needsKey, CancellationToken cancellationToken) =>
        SendAsync(Method.Delete, key, needsKey, cancellationToken);

    public async Task<Issue> AddAsync(string key, string needsKey, CancellationToken cancellationToken) =>
        Ok(await AddRawAsync(key, needsKey, cancellationToken), $"PUT /api/v1/issues/{key}/needs/{needsKey}");

    public async Task<Issue> RemoveAsync(string key, string needsKey, CancellationToken cancellationToken) =>
        Ok(await RemoveRawAsync(key, needsKey, cancellationToken), $"DELETE /api/v1/issues/{key}/needs/{needsKey}");

    private static Issue Ok(RestResponse response, string call)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{call}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    private Task<RestResponse> SendAsync(Method method, string key, string needsKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/issues/{key}/needs/{needsKey}", method);
        return api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }
}
