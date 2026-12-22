using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The five operations of a release's cut, areas and parts as the bearer of <paramref name="token"/>. A raw call answers whatever the
/// server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class AreaClient(ApiClient api, string token)
{
    public async Task<CutPreview> PreviewAsync(Guid releaseId, CancellationToken cancellationToken) =>
        await OkAsync<CutPreview>(new RestRequest($"/api/v1/releases/{releaseId:D}/cut-preview"), string.Empty, cancellationToken);

    public Task<RestResponse> CutRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(With(new RestRequest($"/api/v1/releases/{releaseId:D}/cut", Method.Post), body)), cancellationToken);

    /// <summary>A preview, then the cut of exactly what it showed: nothing held back, the proposed version, no date.</summary>
    public async Task<CutResult> CutAsShownAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var preview = await PreviewAsync(releaseId, cancellationToken);
        var body = AreaBodies.Cut(preview.Contents.Issues.Select(issue => issue.Key).ToArray());
        return await OkAsync<CutResult>(
            With(new RestRequest($"/api/v1/releases/{releaseId:D}/cut", Method.Post), body), body.ToJson(), cancellationToken);
    }

    public async Task<ReleaseContents> ContentsAsync(Guid releaseId, CancellationToken cancellationToken) =>
        await OkAsync<ReleaseContents>(new RestRequest($"/api/v1/releases/{releaseId:D}/contents"), string.Empty, cancellationToken);

    public Task<RestResponse> SetAreaRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(With(new RestRequest($"/api/v1/releases/{releaseId:D}/areas", Method.Put), body)), cancellationToken);

    public async Task<ReleaseArea> SetAreaAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return await OkAsync<ReleaseArea>(
            With(new RestRequest($"/api/v1/releases/{releaseId:D}/areas", Method.Put), body), body.ToJson(), cancellationToken);
    }

    public Task<RestResponse> MovePartRawAsync(Guid releaseId, string key, int part, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(Move(releaseId, key, part)), cancellationToken);

    public async Task<ReleaseContents> MovePartAsync(Guid releaseId, string key, int part, CancellationToken cancellationToken) =>
        await OkAsync<ReleaseContents>(Move(releaseId, key, part), AreaBodies.Part(part).ToJson(), cancellationToken);

    private static RestRequest Move(Guid releaseId, string key, int part) =>
        With(new RestRequest($"/api/v1/releases/{releaseId:D}/issues/{key}/part", Method.Put), AreaBodies.Part(part));

    private static RestRequest With(RestRequest request, CaseBody body) => request.AddStringBody(body.ToJson(), ContentType.Json);

    private async Task<T> OkAsync<T>(RestRequest request, string sent, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(request), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{request.Method} {request.Resource} {sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
