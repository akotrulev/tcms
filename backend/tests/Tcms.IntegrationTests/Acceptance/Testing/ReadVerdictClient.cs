using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// <c>recordTestVerdict</c> and <c>clearTestVerdict</c> as the bearer of <paramref name="token"/>. Each has a raw call and a typed
/// one that expects <c>200</c> and answers the release's row for the issue.
/// </summary>
public sealed class ReadVerdictClient(ApiClient api, string token)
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

    public Task<RestResponse> ClearRawAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Verdict(releaseId, key), Method.Delete);
        if (replaces is { } current)
        {
            request.AddQueryParameter("replaces", current.ToString("D"));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<ReleaseIssue> ClearAsync(Guid releaseId, string key, Guid? replaces, CancellationToken cancellationToken)
    {
        var response = await ClearRawAsync(releaseId, key, replaces, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"DELETE {Verdict(releaseId, key)}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssue>(response);
    }

    private static string Verdict(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/verdict";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
