using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// <c>recordTestVerdict</c>, <c>clearTestVerdict</c> and <c>listTestVerdicts</c> as the bearer of <paramref name="token"/> (<c>string.Empty</c>
/// for nobody). A raw call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class VerdictClient(ApiClient api, string token)
{
    public Task<RestResponse> RecordRawAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Verdict(releaseId, key), Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<ReleaseIssue> RecordAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await RecordRawAsync(releaseId, key, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT {Verdict(releaseId, key)} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssue>(response);
    }

    /// <summary>A null <paramref name="replaces"/> sends no <c>replaces</c> at all.</summary>
    public Task<RestResponse> ClearRawAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Verdict(releaseId, key), Method.Delete);
        if (replaces is { } named)
        {
            request.AddQueryParameter("replaces", named.ToString("D"));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<ReleaseIssue> ClearAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var response = await ClearRawAsync(releaseId, key, replaces, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"DELETE {Verdict(releaseId, key)}?replaces={replaces}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssue>(response);
    }

    public Task<RestResponse> HistoryRawAsync(Guid releaseId, string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(History(releaseId, key))), cancellationToken);

    public async Task<IReadOnlyList<TestVerdict>> HistoryAsync(Guid releaseId, string key, CancellationToken cancellationToken)
    {
        var response = await HistoryRawAsync(releaseId, key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {History(releaseId, key)}: {response.Content}");
        return ApiClient.Deserialize<List<TestVerdict>>(response);
    }

    private static string Verdict(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/verdict";

    private static string History(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/verdicts";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
