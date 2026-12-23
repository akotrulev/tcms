using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using RefinementView = Tcms.Http.Contract.Refinement;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// <c>requestRefinement</c>, and the refinement operations a run and a reviewer use after it, as the bearer of
/// <paramref name="token"/>. A raw call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class RequestClient(ApiClient api, string token)
{
    public Task<RestResponse> AskRawAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        PostAsync($"{Path(key)}/request", body, cancellationToken);

    public Task<RestResponse> ReadRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Path(key)), cancellationToken);

    public async Task<RefinementView> ReadAsync(string key, CancellationToken cancellationToken) =>
        Ok<RefinementView>(await ReadRawAsync(key, cancellationToken), $"GET {Path(key)}");

    public Task<RestResponse> MaterialRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Path(key)}/material"), cancellationToken);

    public async Task<RefinementMaterial> MaterialAsync(string key, CancellationToken cancellationToken) =>
        Ok<RefinementMaterial>(await MaterialRawAsync(key, cancellationToken), $"GET {Path(key)}/material");

    public Task<RestResponse> FileRawAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        PostAsync(Path(key), body, cancellationToken);

    public async Task<RefinementOutcome> FileAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        Ok<RefinementOutcome>(await FileRawAsync(key, body, cancellationToken), $"POST {Path(key)}");

    public async Task<RefinementAcceptResult> AcceptAsync(string key, Guid itemId, CancellationToken cancellationToken)
    {
        var body = new CaseBody().With("items", new[] { new CaseBody().With("itemId", itemId.ToString("D")) });
        return Ok<RefinementAcceptResult>(
            await PostAsync($"{Path(key)}/accept", body, cancellationToken), $"POST {Path(key)}/accept");
    }

    public async Task<RefinementView> RejectAsync(string key, Guid itemId, CancellationToken cancellationToken)
    {
        var body = new CaseBody().With("itemIds", new[] { itemId.ToString("D") });
        return Ok<RefinementView>(await PostAsync($"{Path(key)}/reject", body, cancellationToken), $"POST {Path(key)}/reject");
    }

    private static string Path(string key) => $"/api/v1/issues/{key}/refinement";

    private static T Ok<T>(RestResponse response, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> PostAsync(string path, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(path, Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
