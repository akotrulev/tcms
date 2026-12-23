using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>The refinement operations of one issue, as the bearer of <paramref name="token"/>. Typed calls expect <c>200</c>.</summary>
public sealed class AcceptClient(ApiClient api, string token)
{
    public async Task<RefinementOutcome> ProposeAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        Ok<RefinementOutcome>(await PostAsync(Path(key), body, cancellationToken), $"POST {Path(key)} {body.ToJson()}");

    public async Task<Tcms.Http.Contract.Refinement> ReadAsync(string key, CancellationToken cancellationToken) =>
        Ok<Tcms.Http.Contract.Refinement>(await SendAsync(new RestRequest(Path(key)), cancellationToken), $"GET {Path(key)}");

    public async Task<RefinementMaterial> MaterialAsync(string key, CancellationToken cancellationToken) =>
        Ok<RefinementMaterial>(
            await SendAsync(new RestRequest($"{Path(key)}/material"), cancellationToken), $"GET {Path(key)}/material");

    public Task<RestResponse> AcceptRawAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        PostAsync($"{Path(key)}/accept", body, cancellationToken);

    public async Task<RefinementAcceptResult> AcceptAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        Ok<RefinementAcceptResult>(await AcceptRawAsync(key, body, cancellationToken), $"POST {Path(key)}/accept {body.ToJson()}");

    public Task<RestResponse> RejectRawAsync(string key, IReadOnlyList<Guid> itemIds, CancellationToken cancellationToken)
    {
        var body = new CaseBody().With("itemIds", itemIds.Select(id => id.ToString("D")).ToArray());
        return PostAsync($"{Path(key)}/reject", body, cancellationToken);
    }

    public async Task<Tcms.Http.Contract.Refinement> RejectAsync(string key, IReadOnlyList<Guid> itemIds, CancellationToken cancellationToken) =>
        Ok<Tcms.Http.Contract.Refinement>(await RejectRawAsync(key, itemIds, cancellationToken), $"POST {Path(key)}/reject");

    private static string Path(string key) => $"/api/v1/issues/{key}/refinement";

    private static T Ok<T>(RestResponse response, string request)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{request}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> PostAsync(string path, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(path, Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
