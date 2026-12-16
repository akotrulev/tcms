using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/auth</c>: signing in, the one way a session token is issued.</summary>
public sealed class AuthClient(ApiClient api)
{
    public Task<RestResponse> LoginRawAsync(LoginRequestDto login, CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest("/api/v1/auth/login", Method.Post).AddJsonBody(login), cancellationToken);

    public async Task<AuthResult> LoginAsync(LoginRequestDto login, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        var response = await LoginRawAsync(login, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/auth/login as {login.Email}: {response.Content}");
        return ApiClient.Deserialize<AuthResult>(response);
    }
}
