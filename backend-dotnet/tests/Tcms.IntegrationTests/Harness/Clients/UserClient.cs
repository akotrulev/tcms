using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/users</c>: the company directory, inviting and removing, as the bearer of <paramref name="token"/>.</summary>
public sealed class UserClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/users")), cancellationToken);

    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/users: {response.Content}");
        return ApiClient.Deserialize<List<User>>(response);
    }

    public Task<RestResponse> InviteRawAsync(UserInvitationInput invitation, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/users", Method.Post).AddJsonBody(invitation)), cancellationToken);

    public async Task<UserInvitation> InviteAsync(UserInvitationInput invitation, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        var response = await InviteRawAsync(invitation, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/users '{invitation.Email}': {response.Content}");
        return ApiClient.Deserialize<UserInvitation>(response);
    }

    public Task<RestResponse> RemoveRawAsync(Guid userId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/users/{userId:D}", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
