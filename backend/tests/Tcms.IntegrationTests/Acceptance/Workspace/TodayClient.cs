using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// <c>getToday</c> (<c>GET /api/v1/home/today</c>) as the bearer of <paramref name="token"/>; an empty token sends no credential. A raw
/// call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class TodayClient(ApiClient api, string token)
{
    private const string Path = "/api/v1/home/today";

    public Task<RestResponse> GetRawAsync(string? projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Path);
        if (projectId is not null)
        {
            request.AddQueryParameter("projectId", projectId);
        }

        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    public async Task<Today> GetAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId?.ToString("D"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Path}?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<Today>(response);
    }
}

/// <summary>What the tests read out of Today.</summary>
public static class TodayLists
{
    /// <summary>Everything the read lists: next up, then the caller's, then the open ones.</summary>
    public static IReadOnlyList<TodayItem> All(this Today today)
    {
        ArgumentNullException.ThrowIfNull(today);
        return new[] { today.NextUp }.OfType<TodayItem>().Concat(today.Yours).Concat(today.Open).ToList();
    }

    /// <summary>The items of one kind, next up included, in the order listed.</summary>
    public static IReadOnlyList<TodayItem> Of(this Today today, TodayKind kind) =>
        today.All().Where(item => item.Kind == kind).ToList();
}
