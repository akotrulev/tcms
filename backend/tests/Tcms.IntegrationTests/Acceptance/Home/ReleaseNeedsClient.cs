using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// <c>getNeedsYou</c> (<c>GET /api/v1/home/needs-you</c>) as the bearer of <paramref name="token"/>; a null token sends no credential. A raw
/// call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class ReleaseNeedsClient(ApiClient api, string? token)
{
    private const string Path = "/api/v1/home/needs-you";

    public Task<RestResponse> GetRawAsync(string? projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Path);
        if (projectId is not null)
        {
            request.AddQueryParameter("projectId", projectId);
        }

        if (token is not null)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    public async Task<NeedsYou> GetAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId?.ToString("D"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Path}?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<NeedsYou>(response);
    }
}

/// <summary>What the tests read out of a list.</summary>
public static class ReleaseNeedsList
{
    /// <summary>The items of one kind, in the order the list holds them.</summary>
    public static IReadOnlyList<NeedsYouItem> Of(this NeedsYou list, NeedsYouKind kind)
    {
        ArgumentNullException.ThrowIfNull(list);
        return list.Items.Where(item => item.Kind == kind).ToList();
    }
}
