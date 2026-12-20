using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>The time rollups of issues and epics (plan 032 Q1), as the bearer of <paramref name="token"/>.</summary>
public sealed class TimeRollupClient(ApiClient api, string token)
{
    public Task<RestResponse> IssueRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/time/rollup/issues/{key}"), cancellationToken);

    public async Task<TimeRollup> IssueAsync(string key, CancellationToken cancellationToken) =>
        Read<TimeRollup>(await IssueRawAsync(key, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> IssuesRawAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var request = new RestRequest("/api/v1/time/rollup/issues");
        foreach (var key in keys)
        {
            request.AddQueryParameter("key", key);
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<List<TimeRollup>> IssuesAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) =>
        Read<List<TimeRollup>>(await IssuesRawAsync(keys, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> EpicRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/time/rollup/epics/{key}"), cancellationToken);

    public async Task<EpicTimeRollup> EpicAsync(string key, CancellationToken cancellationToken) =>
        Read<EpicTimeRollup>(await EpicRawAsync(key, cancellationToken), HttpStatusCode.OK);

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);

    private static RestRequest Json<T>(string path, Method method, T body) =>
        new RestRequest(path, method).AddStringBody(JsonSerializer.Serialize(body, TcmsJson.Options), ContentType.Json);

    private static T Read<T>(RestResponse response, HttpStatusCode expected)
    {
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"{response.Request.Method} {response.Request.Resource}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }
}
