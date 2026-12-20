using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/auth</c>: signing in — the one way a session token is issued — and redeeming an invitation. Anonymous.</summary>
public sealed class AuthClient(ApiClient api)
{
    public Task<RestResponse> LoginRawAsync(LoginRequestDto login, CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest("/api/v1/auth/login", Method.Post).AddJsonBody(login), cancellationToken);

    /// <summary>Signs in from the client address <paramref name="clientAddress"/> (an in-process host only; see <see cref="ClientAddressSeam"/>).</summary>
    public Task<RestResponse> LoginFromRawAsync(LoginRequestDto login, string clientAddress, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest("/api/v1/auth/login", Method.Post).AddJsonBody(login).AddHeader(ClientAddressSeam.HeaderName, clientAddress),
            cancellationToken);

    /// <summary>
    /// Signs in with each of <paramref name="logins"/> in turn — from <paramref name="clientAddress"/> when there is
    /// one — and returns every answer, in order.
    /// </summary>
    public async Task<IReadOnlyList<RestResponse>> LoginEachRawAsync(
        IReadOnlyList<LoginRequestDto> logins, string? clientAddress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(logins);
        var responses = new List<RestResponse>();
        foreach (var login in logins)
        {
            responses.Add(clientAddress is null
                ? await LoginRawAsync(login, cancellationToken)
                : await LoginFromRawAsync(login, clientAddress, cancellationToken));
        }

        return responses;
    }

    public async Task<AuthResult> LoginAsync(LoginRequestDto login, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        var response = await LoginRawAsync(login, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/auth/login as {login.Email}: {response.Content}");
        return ApiClient.Deserialize<AuthResult>(response);
    }

    /// <summary>Signs in as <paramref name="account"/> with its own password and returns the session token.</summary>
    public async Task<string> SessionForAsync(SeededAccount account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        var session = await LoginAsync(
            new LoginRequestDto { Email = account.Email, Password = account.Password }, HttpStatusCode.OK, cancellationToken);
        return session.Token;
    }

    /// <summary>Discards a session, with <paramref name="token"/> as the bearer.</summary>
    public Task<RestResponse> LogoutRawAsync(string token, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest("/api/v1/auth/logout", Method.Post).AddHeader("Authorization", $"Bearer {token}"),
            cancellationToken);

    public Task<RestResponse> PreviewInvitationRawAsync(string invitationToken, CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest($"/api/v1/auth/invitations/{Uri.EscapeDataString(invitationToken)}"), cancellationToken);

    /// <summary>Asks for the same invitation <paramref name="times"/> times and returns every answer, in order.</summary>
    public async Task<IReadOnlyList<RestResponse>> PreviewInvitationRepeatedlyRawAsync(
        string invitationToken, int times, CancellationToken cancellationToken)
    {
        var responses = new List<RestResponse>();
        foreach (var _ in Enumerable.Range(0, times))
        {
            responses.Add(await PreviewInvitationRawAsync(invitationToken, cancellationToken));
        }

        return responses;
    }

    public async Task<InvitationPreview> PreviewInvitationAsync(
        string invitationToken, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await PreviewInvitationRawAsync(invitationToken, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/auth/invitations/{{token}}: {response.Content}");
        return ApiClient.Deserialize<InvitationPreview>(response);
    }

    public Task<RestResponse> AcceptInvitationRawAsync(
        string invitationToken, InvitationAcceptDto accept, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest($"/api/v1/auth/invitations/{Uri.EscapeDataString(invitationToken)}/accept", Method.Post).AddJsonBody(accept),
            cancellationToken);
}
