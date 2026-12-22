using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary><c>PUT /api/v1/issues/{key}/needs/{needsKey}</c> as the bearer of <paramref name="token"/>, to arrange the needs a cut meets.</summary>
public sealed class JointNeedClient(ApiClient api, string token)
{
    public async Task AddAsync(string key, string needsKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/issues/{key}/needs/{needsKey}", Method.Put)
            .AddHeader("Authorization", $"Bearer {token}");
        var response = await api.ExecuteAsync(request, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/issues/{key}/needs/{needsKey}: {response.Content}");
    }
}
