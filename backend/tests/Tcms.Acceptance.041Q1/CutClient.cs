using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The preview, the cut and the contents of one release, as the bearer of <paramref name="token"/>. Every operation has a raw call and a
/// typed one that expects <c>200</c>.
/// </summary>
public sealed class CutClient(ApiClient api, string token)
{
    public Task<RestResponse> PreviewRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/cut-preview")), cancellationToken);

    public async Task<CutPreview> PreviewAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var response = await PreviewRawAsync(releaseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/releases/{releaseId}/cut-preview: {response.Content}");
        return ApiClient.Deserialize<CutPreview>(response);
    }

    public Task<RestResponse> CutRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/cut", Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<CutResult> CutAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CutRawAsync(releaseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/releases/{releaseId}/cut {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<CutResult>(response);
    }

    public Task<RestResponse> ContentsRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/contents")), cancellationToken);

    public async Task<ReleaseContents> ContentsAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var response = await ContentsRawAsync(releaseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/releases/{releaseId}/contents: {response.Content}");
        return ApiClient.Deserialize<ReleaseContents>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
