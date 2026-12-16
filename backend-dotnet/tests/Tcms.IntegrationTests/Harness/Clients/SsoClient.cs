using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/auth/sso</c>: the two browser legs of company SSO. Anonymous; each answers <c>302</c>, read with
/// <see cref="BrowserRedirect.From"/>.
/// </summary>
public sealed class SsoClient(ApiClient api)
{
    public Task<RestResponse> AuthorizeRawAsync(Guid providerId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest($"/api/v1/auth/sso/{providerId:D}/authorize"), cancellationToken);

    public async Task<BrowserRedirect> AuthorizeAsync(Guid providerId, CancellationToken cancellationToken) =>
        BrowserRedirect.Expect(await AuthorizeRawAsync(providerId, cancellationToken), $"GET /api/v1/auth/sso/{providerId}/authorize");

    public Task<RestResponse> CallbackRawAsync(string state, string code, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest("/api/v1/auth/sso/callback").AddQueryParameter("state", state).AddQueryParameter("code", code),
            cancellationToken);

    public async Task<BrowserRedirect> CallbackAsync(string state, string code, CancellationToken cancellationToken) =>
        BrowserRedirect.Expect(await CallbackRawAsync(state, code, cancellationToken), "GET /api/v1/auth/sso/callback");
}
