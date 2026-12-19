using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The board reads that carry <c>allowedTransitions</c>: a project's boards, one board's cards, and the person's own
/// <c>GET /board</c> (plan 030 Q1, for the review-to-close tests; Q2 and Q3 extend it).
/// </summary>
public sealed class BoardClient(ApiClient api, string token)
{
    public async Task<IReadOnlyList<BoardSummary>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/boards")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/boards: {response.Content}");
        return ApiClient.Deserialize<List<BoardSummary>>(response);
    }

    public async Task<BoardContents> CardsAsync(Guid boardId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/boards/{boardId:D}/cards")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/boards/{boardId}/cards: {response.Content}");
        return ApiClient.Deserialize<BoardContents>(response);
    }

    /// <summary><c>GET /board?projectId=</c>: the caller's own cards in one project.</summary>
    public async Task<IReadOnlyList<BoardCard>> MineAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/board").AddQueryParameter("projectId", projectId.ToString("D"))), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/board?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<List<BoardCard>>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
