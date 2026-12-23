using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// <c>getReleasePack</c>, <c>getPackMaterial</c>, <c>savePackEntry</c> and <c>setPackNote</c> as the bearer of <paramref name="token"/>. A raw
/// call answers whatever the server said; a typed one expects <c>200</c>. A null area is "No area" and is left off the request.
/// </summary>
public sealed class PackEntryClient(ApiClient api, string token)
{
    public Task<RestResponse> PackRawAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        SendAsync(Part(new RestRequest(Pack(releaseId)), areaId, part), cancellationToken);

    public async Task<ReleasePack> PackAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        Expect<ReleasePack>(
            await PackRawAsync(releaseId, areaId, part, cancellationToken), $"GET {Pack(releaseId)}?areaId={areaId}&part={part}");

    public Task<RestResponse> MaterialRawAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        SendAsync(Part(new RestRequest(Material(releaseId)), areaId, part), cancellationToken);

    public async Task<PackMaterial> MaterialAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        Expect<PackMaterial>(
            await MaterialRawAsync(releaseId, areaId, part, cancellationToken), $"GET {Material(releaseId)}?areaId={areaId}&part={part}");

    public Task<RestResponse> SaveRawAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Sheet(releaseId, key), Method.Put), body), cancellationToken);

    public async Task<PackIssue> SaveAsync(Guid releaseId, string key, CaseBody body, CancellationToken cancellationToken) =>
        Expect<PackIssue>(await SaveRawAsync(releaseId, key, body, cancellationToken), $"PUT {Sheet(releaseId, key)} {body.ToJson()}");

    public Task<RestResponse> NoteRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Note(releaseId), Method.Put), body), cancellationToken);

    public async Task<ReleasePack> NoteAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<ReleasePack>(await NoteRawAsync(releaseId, body, cancellationToken), $"PUT {Note(releaseId)} {body.ToJson()}");

    private static string Pack(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/pack";

    private static string Material(Guid releaseId) => $"{Pack(releaseId)}/material";

    private static string Note(Guid releaseId) => $"{Pack(releaseId)}/note";

    private static string Sheet(Guid releaseId, string key) => $"/api/v1/releases/{releaseId:D}/issues/{key}/sheet";

    private static RestRequest Part(RestRequest request, Guid? areaId, int part)
    {
        if (areaId is { } area)
        {
            request.AddQueryParameter("areaId", area.ToString("D"));
        }

        return request.AddQueryParameter("part", part);
    }

    private static RestRequest With(RestRequest request, CaseBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return request.AddStringBody(body.ToJson(), ContentType.Json);
    }

    private static T Expect<T>(RestResponse response, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
