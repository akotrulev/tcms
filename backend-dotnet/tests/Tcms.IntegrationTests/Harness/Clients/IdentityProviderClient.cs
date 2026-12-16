using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/identity-providers</c>: a company's SSO and directory providers and its claimed email domains, as the
/// bearer of <paramref name="token"/> (<c>string.Empty</c> for anonymous).
/// </summary>
public sealed class IdentityProviderClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/identity-providers")), cancellationToken);

    public async Task<IReadOnlyList<IdentityProvider>> ListAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/identity-providers: {response.Content}");
        return ApiClient.Deserialize<List<IdentityProvider>>(response);
    }

    public Task<RestResponse> RegisterRawAsync(IdentityProviderBodyDto body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/identity-providers", Method.Post).AddJsonBody(body)), cancellationToken);

    public async Task<IdentityProvider> RegisterAsync(IdentityProviderBodyDto body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var response = await RegisterRawAsync(body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/identity-providers '{body.Key}': {response.Content}");
        return ApiClient.Deserialize<IdentityProvider>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid providerId, IdentityProviderBodyDto body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/identity-providers/{providerId:D}", Method.Put).AddJsonBody(body)), cancellationToken);

    public async Task<IdentityProvider> UpdateAsync(
        Guid providerId, IdentityProviderBodyDto body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(providerId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/identity-providers/{providerId}: {response.Content}");
        return ApiClient.Deserialize<IdentityProvider>(response);
    }

    public Task<RestResponse> DomainsRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/identity-providers/email-domains")), cancellationToken);

    public async Task<EmailDomains> DomainsAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await DomainsRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/identity-providers/email-domains: {response.Content}");
        return ApiClient.Deserialize<EmailDomains>(response);
    }

    public Task<RestResponse> PutDomainsRawAsync(EmailDomains domains, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/identity-providers/email-domains", Method.Put).AddJsonBody(domains)), cancellationToken);

    public async Task<EmailDomains> PutDomainsAsync(EmailDomains domains, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await PutDomainsRawAsync(domains, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/identity-providers/email-domains: {response.Content}");
        return ApiClient.Deserialize<EmailDomains>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
