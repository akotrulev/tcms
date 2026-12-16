using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/auth/social</c>: the configured providers and the two browser legs of social sign-in. Anonymous.</summary>
public sealed class SocialClient(ApiClient api)
{
    public Task<RestResponse> ProvidersRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest("/api/v1/auth/social/providers"), cancellationToken);

    public async Task<SocialProviderList> ProvidersAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ProvidersRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/auth/social/providers: {response.Content}");
        return ApiClient.Deserialize<SocialProviderList>(response);
    }

    /// <summary>The authorize leg for <paramref name="provider"/> as written in the path — a name the contract may not know.</summary>
    public async Task<BrowserRedirect> AuthorizeAsync(string provider, CancellationToken cancellationToken) =>
        BrowserRedirect.Expect(
            await api.ExecuteAsync(new RestRequest($"/api/v1/auth/social/{Uri.EscapeDataString(provider)}/authorize"), cancellationToken),
            $"GET /api/v1/auth/social/{provider}/authorize");

    public async Task<BrowserRedirect> CallbackAsync(string state, string code, CancellationToken cancellationToken) =>
        BrowserRedirect.Expect(
            await api.ExecuteAsync(
                new RestRequest("/api/v1/auth/social/callback").AddQueryParameter("state", state).AddQueryParameter("code", code),
                cancellationToken),
            "GET /api/v1/auth/social/callback");
}
