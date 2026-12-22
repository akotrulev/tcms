using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>The verdict operations as the bearer of <paramref name="token"/>, to arrange a step and to read what a step left.</summary>
public sealed class StepVerdictClient(ApiClient api, string token)
{
    public Task<RestResponse> RecordRawAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(
            new RestRequest(Verdict(releaseId, key), Method.Put).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public async Task<ReleaseIssue> RecordAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await RecordRawAsync(releaseId, key, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT {Verdict(releaseId, key)} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssue>(response);
    }

    public Task<RestResponse> ClearRawAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Verdict(releaseId, key), Method.Delete);
        if (replaces is { } named)
        {
            request.AddQueryParameter("replaces", named.ToString("D"));
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<ReleaseIssue> ClearAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var response = await ClearRawAsync(releaseId, key, replaces, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"DELETE {Verdict(releaseId, key)}?replaces={replaces}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssue>(response);
    }

    public async Task<IReadOnlyList<TestVerdict>> HistoryAsync(Guid releaseId, string key, CancellationToken cancellationToken)
    {
        var response = await SendAsync(new RestRequest($"{Verdict(releaseId, key)}s"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Verdict(releaseId, key)}s: {response.Content}");
        return ApiClient.Deserialize<List<TestVerdict>>(response);
    }

    private static string Verdict(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/verdict";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
