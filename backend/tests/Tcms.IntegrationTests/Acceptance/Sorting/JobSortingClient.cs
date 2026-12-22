using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// What the Q3 tests send that the harness has no client for: the sorting operations <c>tcms_write_sorting</c> calls, and
/// the labels of an issue. <paramref name="token"/> is the bearer.
/// </summary>
public sealed class JobSortingClient(ApiClient api, string token)
{
    public Task<RestResponse> TakeRawAsync(Guid projectId, int limit, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(Post($"/api/v1/projects/{projectId:D}/sorting/take", new CaseBody().With("limit", limit))), cancellationToken);

    public async Task<SortingBatch> TakeAsync(Guid projectId, int limit, CancellationToken cancellationToken)
    {
        var response = await TakeRawAsync(projectId, limit, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST sorting/take: {response.Content}");
        return ApiClient.Deserialize<SortingBatch>(response);
    }

    public Task<RestResponse> ApplyRawAsync(Guid projectId, IReadOnlyList<CaseBody> results, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(Post($"/api/v1/projects/{projectId:D}/sorting/apply", new CaseBody().With("results", results))),
            cancellationToken);

    public async Task<SortingOutcome> ApplyAsync(Guid projectId, IReadOnlyList<CaseBody> results, CancellationToken cancellationToken)
    {
        var response = await ApplyRawAsync(projectId, results, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST sorting/apply: {response.Content}");
        return ApiClient.Deserialize<SortingOutcome>(response);
    }

    public Task<RestResponse> RequestRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/sorting/request", Method.Post)), cancellationToken);

    public async Task<Label> CreateLabelAsync(Guid projectId, string name, CancellationToken cancellationToken)
    {
        var request = Post($"/api/v1/projects/{projectId:D}/labels", new CaseBody().With("name", name).With("color", "#336699"));
        var response = await api.ExecuteAsync(Authorized(request), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST labels: {response.Content}");
        return ApiClient.Deserialize<Label>(response);
    }

    public async Task PutLabelsAsync(string key, Guid labelId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/issues/{key}/labels", Method.Put)
            .AddStringBody(new CaseBody().With("labelIds", new[] { labelId }).ToJson(), ContentType.Json);
        var response = await api.ExecuteAsync(Authorized(request), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/issues/{key}/labels: {response.Content}");
    }

    private static RestRequest Post(string path, CaseBody body) =>
        new RestRequest(path, Method.Post).AddStringBody(body.ToJson(), ContentType.Json);

    private RestRequest Authorized(RestRequest request) => request.AddHeader("Authorization", $"Bearer {token}");
}
