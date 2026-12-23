using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The pack operations a writer and an asker use, as the bearer of <paramref name="token"/>: a session, an assistant's token or a job's own
/// credential. A raw call answers whatever the server said; a typed one expects <c>200</c>. A null area is "No area" and is left off.
/// </summary>
public sealed class PackWriteClient(ApiClient api, string token)
{
    public Task<ReleasePack> PackAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        OkAsync<ReleasePack>(Part(releaseId, "pack", areaId, part), string.Empty, cancellationToken);

    public async Task<string> PromptAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        (await OkAsync<PackPrompt>(Part(releaseId, "pack/prompt", areaId, part), string.Empty, cancellationToken)).Text;

    public Task<PackMaterial> MaterialAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        OkAsync<PackMaterial>(Part(releaseId, "pack/material", areaId, part), string.Empty, cancellationToken);

    public Task<PackIssue> SaveAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/releases/{releaseId:D}/issues/{key}/sheet", Method.Put)
            .AddStringBody(body.ToJson(), ContentType.Json);
        return OkAsync<PackIssue>(request, body.ToJson(), cancellationToken);
    }

    public Task<RestResponse> WriteRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/releases/{releaseId:D}/pack/write", Method.Post)
            .AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    private static RestRequest Part(Guid releaseId, string resource, Guid? areaId, int part)
    {
        var request = new RestRequest($"/api/v1/releases/{releaseId:D}/{resource}")
            .AddQueryParameter("part", part.ToString(CultureInfo.InvariantCulture));
        return areaId is { } area ? request.AddQueryParameter("areaId", area.ToString("D")) : request;
    }

    private async Task<T> OkAsync<T>(RestRequest request, string sent, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(request), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{request.Method} {request.Resource} {sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
