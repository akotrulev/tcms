using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The pack of one part, its prompt, its tester note and one issue's sheet entry, as the bearer of <paramref name="token"/>. A raw call
/// answers whatever the server said; a typed one expects <c>200</c>. A null area is "No area": the query leaves <c>areaId</c> out.
/// </summary>
public sealed class PackPromptClient(ApiClient api, string token)
{
    public async Task<string> PromptAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        (await OkAsync<PackPrompt>(Part(releaseId, "pack/prompt", areaId, part), string.Empty, cancellationToken)).Text;

    public Task<ReleasePack> PackAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        OkAsync<ReleasePack>(Part(releaseId, "pack", areaId, part), string.Empty, cancellationToken);

    public Task<RestResponse> NoteRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(Note(releaseId, body)), cancellationToken);

    public Task<ReleasePack> NoteAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return OkAsync<ReleasePack>(Note(releaseId, body), body.ToJson(), cancellationToken);
    }

    public Task<PackIssue> SaveAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/releases/{releaseId:D}/issues/{key}/sheet", Method.Put)
            .AddStringBody(body.ToJson(), ContentType.Json);
        return OkAsync<PackIssue>(request, body.ToJson(), cancellationToken);
    }

    private static RestRequest Note(Guid releaseId, CaseBody body) =>
        new RestRequest($"/api/v1/releases/{releaseId:D}/pack/note", Method.Put).AddStringBody(body.ToJson(), ContentType.Json);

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
