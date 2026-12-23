using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary><c>getNeedsYou</c> as the bearer of <paramref name="token"/>.</summary>
public sealed class ProposalHomeClient(ApiClient api, string token)
{
    private const string Path = "/api/v1/home/needs-you";

    /// <summary>What waits on the bearer, expecting <c>200</c>.</summary>
    public async Task<NeedsYou> NeedsYouAsync(CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            new RestRequest(Path).AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Path}: {response.Content}");
        return ApiClient.Deserialize<NeedsYou>(response);
    }
}
