using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/me/social-identities</c>: the caller's own linked social identities, asked with <paramref name="token"/>
/// (<c>string.Empty</c> for anonymous). A provider is written as the path carries it, so an unknown one can be asked.
/// </summary>
public sealed class SocialIdentityClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/social-identities")), cancellationToken);

    public async Task<SocialIdentityList> ListAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/me/social-identities: {response.Content}");
        return ApiClient.Deserialize<SocialIdentityList>(response);
    }

    public Task<RestResponse> BeginLinkRawAsync(string provider, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/me/social-identities/{Uri.EscapeDataString(provider)}", Method.Post)),
            cancellationToken);

    public async Task<SocialRedirect> BeginLinkAsync(string provider, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await BeginLinkRawAsync(provider, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/me/social-identities/{provider}: {response.Content}");
        return ApiClient.Deserialize<SocialRedirect>(response);
    }

    public Task<RestResponse> UnlinkRawAsync(string provider, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/me/social-identities/{Uri.EscapeDataString(provider)}", Method.Delete)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
