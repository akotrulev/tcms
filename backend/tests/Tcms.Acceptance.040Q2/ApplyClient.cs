using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The sorting and area-proposal operations of one project (plan 040), as the bearer of <paramref name="token"/>
/// (<c>string.Empty</c> for anonymous), and the confirm operation of one issue.
/// </summary>
public sealed class ApplyClient(ApiClient api, string token)
{
    public Task<RestResponse> TakeRawAsync(Guid projectId, int? limit, CancellationToken cancellationToken)
    {
        var body = limit is { } most ? new CaseBody().With("limit", most) : new CaseBody();
        return SendAsync(Method.Post, $"/api/v1/projects/{projectId:D}/sorting/take", body, cancellationToken);
    }

    public async Task<SortingBatch> TakeAsync(Guid projectId, int? limit, CancellationToken cancellationToken) =>
        Read<SortingBatch>(await TakeRawAsync(projectId, limit, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> ApplyRawAsync(Guid projectId, IReadOnlyList<CaseBody> answers, CancellationToken cancellationToken) =>
        SendAsync(
            Method.Post,
            $"/api/v1/projects/{projectId:D}/sorting/apply",
            new CaseBody().With("results", answers),
            cancellationToken);

    public async Task<SortingOutcome> ApplyAsync(Guid projectId, IReadOnlyList<CaseBody> answers, CancellationToken cancellationToken) =>
        Read<SortingOutcome>(await ApplyRawAsync(projectId, answers, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> RequestRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(Method.Post, $"/api/v1/projects/{projectId:D}/sorting/request", null, cancellationToken);

    public async Task<SortingRequestResult> RequestAsync(Guid projectId, CancellationToken cancellationToken) =>
        Read<SortingRequestResult>(await RequestRawAsync(projectId, cancellationToken), HttpStatusCode.Accepted);

    public Task<RestResponse> ProposalsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(Method.Get, $"/api/v1/projects/{projectId:D}/area-proposals", null, cancellationToken);

    public async Task<IReadOnlyList<AreaProposal>> ProposalsAsync(Guid projectId, CancellationToken cancellationToken) =>
        Read<List<AreaProposal>>(await ProposalsRawAsync(projectId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> AcceptRawAsync(Guid projectId, CaseBody decision, CancellationToken cancellationToken) =>
        SendAsync(Method.Post, $"/api/v1/projects/{projectId:D}/area-proposals/accept", decision, cancellationToken);

    public async Task<ClassificationValue> AcceptAsync(Guid projectId, CaseBody decision, CancellationToken cancellationToken) =>
        Read<ClassificationValue>(await AcceptRawAsync(projectId, decision, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DismissRawAsync(Guid projectId, string name, CancellationToken cancellationToken) =>
        SendAsync(
            Method.Post, $"/api/v1/projects/{projectId:D}/area-proposals/dismiss", new CaseBody().With("name", name), cancellationToken);

    public Task<RestResponse> ConfirmRawAsync(string key, CancellationToken cancellationToken) =>
        SendAsync(Method.Post, $"/api/v1/issues/{key}/sorting/confirm", null, cancellationToken);

    public async Task<Issue> ConfirmAsync(string key, CancellationToken cancellationToken) =>
        Read<Issue>(await ConfirmRawAsync(key, cancellationToken), HttpStatusCode.OK);

    private static T Read<T>(RestResponse response, HttpStatusCode expected)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{response.Request.Method} {response.Request.Resource}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(Method method, string path, CaseBody? body, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path, method);
        if (body is not null)
        {
            request.AddStringBody(body.ToJson(), ContentType.Json);
        }

        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }
}
