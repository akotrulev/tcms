using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The request for case suggestions, and the calls a run of it makes on an issue, as the bearer of <paramref name="token"/>. A
/// raw call answers whatever the server said; a typed one expects success.
/// </summary>
public sealed class SuggestRequestClient(ApiClient api, string token)
{
    public Task<RestResponse> RequestRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/request", Method.Post), cancellationToken);

    /// <summary>The id of the job the request answers, expecting <c>202</c>.</summary>
    public async Task<Guid> RequestAsync(string key, CancellationToken cancellationToken) =>
        Expect<CaseSuggestionRequest>(
            await RequestRawAsync(key, cancellationToken), HttpStatusCode.Accepted, $"POST {Suggestions(key)}/request").JobId;

    public Task<RestResponse> ListRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Suggestions(key)), cancellationToken);

    public async Task<IReadOnlyList<CaseSuggestion>> ListAsync(string key, CancellationToken cancellationToken) =>
        Expect<List<CaseSuggestion>>(await ListRawAsync(key, cancellationToken), HttpStatusCode.OK, $"GET {Suggestions(key)}");

    public Task<RestResponse> SuggestRawAsync(string key, string caseKey, string reason, CancellationToken cancellationToken)
    {
        var item = new CaseBody().With("caseKey", caseKey).With("reason", reason);
        var body = new CaseBody().With("suggestions", new[] { item });
        return SendAsync(
            new RestRequest(Suggestions(key), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public async Task<CaseSuggestionsOutcome> SuggestAsync(
        string key, string caseKey, string reason, CancellationToken cancellationToken) =>
        Expect<CaseSuggestionsOutcome>(
            await SuggestRawAsync(key, caseKey, reason, cancellationToken), HttpStatusCode.OK, $"POST {Suggestions(key)}");

    public Task<RestResponse> AcceptRawAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/{suggestionId:D}/accept", Method.Post), cancellationToken);

    public Task<RestResponse> RejectRawAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/{suggestionId:D}/reject", Method.Post), cancellationToken);

    public Task<RestResponse> MaterialRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/material"), cancellationToken);

    public async Task<IReadOnlyList<IssueTestCase>> LinkedAsync(string key, CancellationToken cancellationToken) =>
        Expect<List<IssueTestCase>>(
            await SendAsync(new RestRequest($"/api/v1/issues/{key}/test-cases"), cancellationToken),
            HttpStatusCode.OK,
            $"GET /api/v1/issues/{key}/test-cases");

    private static string Suggestions(string key) => $"/api/v1/issues/{key}/case-suggestions";

    private static T Expect<T>(RestResponse response, HttpStatusCode status, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(status), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
