using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary><c>requestDigest</c> as the bearer of <paramref name="token"/>.</summary>
public sealed class DigestClient(ApiClient api, string token)
{
    /// <summary><c>POST /projects/{id}/digest/request</c>; a null <paramref name="since"/> is left out of the body.</summary>
    public Task<RestResponse> RequestRawAsync(Guid projectId, string? since, CancellationToken cancellationToken)
    {
        var body = since is null ? new CaseBody() : new CaseBody().With("since", since);
        return api.ExecuteAsync(
            new RestRequest($"/api/v1/projects/{projectId:D}/digest/request", Method.Post)
                .AddHeader("Authorization", $"Bearer {token}")
                .AddStringBody(body.ToJson(), ContentType.Json),
            cancellationToken);
    }
}
