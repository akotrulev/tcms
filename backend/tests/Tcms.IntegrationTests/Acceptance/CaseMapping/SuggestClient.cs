using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// An issue's case suggestions, their material and its linked cases, as the bearer of <paramref name="token"/>. A raw call answers
/// whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class SuggestClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Suggestions(key)), cancellationToken);

    public async Task<IReadOnlyList<CaseSuggestion>> ListAsync(string key, CancellationToken cancellationToken) =>
        Expect<List<CaseSuggestion>>(await ListRawAsync(key, cancellationToken), $"GET {Suggestions(key)}");

    public Task<RestResponse> SuggestRawAsync(
        string key, IReadOnlyList<(string CaseKey, string Reason)> suggestions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(suggestions);
        var items = suggestions.Select(item => new CaseBody().With("caseKey", item.CaseKey).With("reason", item.Reason)).ToList();
        return SendAsync(
            With(new RestRequest(Suggestions(key), Method.Post), new CaseBody().With("suggestions", items)), cancellationToken);
    }

    public async Task<CaseSuggestionsOutcome> SuggestAsync(
        string key, IReadOnlyList<(string CaseKey, string Reason)> suggestions, CancellationToken cancellationToken) =>
        Expect<CaseSuggestionsOutcome>(await SuggestRawAsync(key, suggestions, cancellationToken), $"POST {Suggestions(key)}");

    public Task<RestResponse> AcceptRawAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/{suggestionId:D}/accept", Method.Post), cancellationToken);

    public async Task<IReadOnlyList<IssueTestCase>> AcceptAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        Expect<List<IssueTestCase>>(
            await AcceptRawAsync(key, suggestionId, cancellationToken), $"POST {Suggestions(key)}/{suggestionId}/accept");

    public Task<RestResponse> RejectRawAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/{suggestionId:D}/reject", Method.Post), cancellationToken);

    public async Task<IReadOnlyList<IssueTestCase>> RejectAsync(string key, Guid suggestionId, CancellationToken cancellationToken) =>
        Expect<List<IssueTestCase>>(
            await RejectRawAsync(key, suggestionId, cancellationToken), $"POST {Suggestions(key)}/{suggestionId}/reject");

    public Task<RestResponse> MaterialRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Suggestions(key)}/material"), cancellationToken);

    public async Task<CaseSuggestionMaterial> MaterialAsync(string key, CancellationToken cancellationToken) =>
        Expect<CaseSuggestionMaterial>(await MaterialRawAsync(key, cancellationToken), $"GET {Suggestions(key)}/material");

    /// <summary><c>POST /issues/{key}/test-cases</c>: adds to what is linked.</summary>
    public Task<RestResponse> AddRawAsync(string key, IReadOnlyList<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        var body = new CaseBody().With("caseIds", caseIds.Select(id => id.ToString("D")).ToArray());
        return SendAsync(With(new RestRequest(Linked(key), Method.Post), body), cancellationToken);
    }

    public async Task<IReadOnlyList<IssueTestCase>> AddAsync(string key, IReadOnlyList<Guid> caseIds, CancellationToken cancellationToken) =>
        Expect<List<IssueTestCase>>(await AddRawAsync(key, caseIds, cancellationToken), $"POST {Linked(key)}");

    public async Task<IReadOnlyList<IssueTestCase>> LinkedAsync(string key, CancellationToken cancellationToken) =>
        Expect<List<IssueTestCase>>(
            await SendAsync(new RestRequest(Linked(key)), cancellationToken), $"GET {Linked(key)}");

    private static string Suggestions(string key) => $"/api/v1/issues/{key}/case-suggestions";

    private static string Linked(string key) => $"/api/v1/issues/{key}/test-cases";

    private static RestRequest With(RestRequest request, CaseBody body) => request.AddStringBody(body.ToJson(), ContentType.Json);

    private static T Expect<T>(RestResponse response, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
