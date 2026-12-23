using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// <c>getReleaseIssueCases</c>, and the <c>suggestCases</c> write that arranges a waiting suggestion, as the bearer of
/// <paramref name="token"/> (<c>string.Empty</c> for nobody). A raw call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class ReleaseCaseClient(ApiClient api, string token)
{
    public Task<RestResponse> CasesRawAsync(Guid releaseId, string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Cases(releaseId, key))), cancellationToken);

    public async Task<ReleaseIssueCases> CasesAsync(Guid releaseId, string key, CancellationToken cancellationToken)
    {
        var response = await CasesRawAsync(releaseId, key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Cases(releaseId, key)}: {response.Content}");
        return ApiClient.Deserialize<ReleaseIssueCases>(response);
    }

    public async Task<CaseSuggestionsOutcome> SuggestAsync(
        string key, IReadOnlyList<(string CaseKey, string Reason)> suggestions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(suggestions);
        var body = new CaseBody().With(
            "suggestions", suggestions.Select(item => new CaseBody().With("caseKey", item.CaseKey).With("reason", item.Reason)));
        var path = $"/api/v1/issues/{key}/case-suggestions";
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest(path, Method.Post).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST {path} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<CaseSuggestionsOutcome>(response);
    }

    private static string Cases(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/cases";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
