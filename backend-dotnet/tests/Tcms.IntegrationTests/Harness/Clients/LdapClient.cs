using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>POST /api/v1/auth/ldap/{providerId}/login</c>: signing in with a directory password. Anonymous.</summary>
public sealed class LdapClient(ApiClient api)
{
    public Task<RestResponse> LoginRawAsync(Guid providerId, DirectoryLoginDto login, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest($"/api/v1/auth/ldap/{providerId:D}/login", Method.Post).AddJsonBody(login), cancellationToken);

    public async Task<AuthResult> LoginAsync(
        Guid providerId, DirectoryLoginDto login, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        var response = await LoginRawAsync(providerId, login, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/auth/ldap/{providerId}/login as {login.Email}: {response.Content}");
        return ApiClient.Deserialize<AuthResult>(response);
    }
}
