using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using RefinementView = Tcms.Http.Contract.Refinement;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// <c>getRefinement</c>, <c>getRefinementMaterial</c>, <c>proposeRefinement</c> and <c>rejectRefinementItems</c> as the bearer of
/// <paramref name="token"/> (<c>string.Empty</c> for anonymous). A raw call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class FilingClient(ApiClient api, string token)
{
    public Task<RestResponse> ReadRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Path(key)), cancellationToken);

    public async Task<RefinementView> ReadAsync(string key, CancellationToken cancellationToken) =>
        Ok<RefinementView>(await ReadRawAsync(key, cancellationToken), $"GET {Path(key)}");

    public Task<RestResponse> MaterialRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Path(key)}/material"), cancellationToken);

    public async Task<RefinementMaterial> MaterialAsync(string key, CancellationToken cancellationToken) =>
        Ok<RefinementMaterial>(await MaterialRawAsync(key, cancellationToken), $"GET {Path(key)}/material");

    public Task<RestResponse> FileRawAsync(string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Path(key), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public async Task<RefinementOutcome> FileAsync(string key, CaseBody body, CancellationToken cancellationToken) =>
        Ok<RefinementOutcome>(await FileRawAsync(key, body, cancellationToken), $"POST {Path(key)} {body.ToJson()}");

    public Task<RestResponse> RejectRawAsync(string key, IReadOnlyList<Guid> itemIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        var body = new CaseBody().With("itemIds", itemIds.Select(id => id.ToString("D")).ToArray());
        return SendAsync(
            new RestRequest($"{Path(key)}/reject", Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public async Task<RefinementView> RejectAsync(string key, IReadOnlyList<Guid> itemIds, CancellationToken cancellationToken) =>
        Ok<RefinementView>(await RejectRawAsync(key, itemIds, cancellationToken), $"POST {Path(key)}/reject");

    private static string Path(string key) => $"/api/v1/issues/{key}/refinement";

    private static T Ok<T>(RestResponse response, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
