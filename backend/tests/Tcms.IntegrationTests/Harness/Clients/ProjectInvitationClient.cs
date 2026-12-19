using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>POST /api/v1/projects/{projectId}/invitations</c>, as the bearer of <paramref name="token"/>.</summary>
public sealed class ProjectInvitationClient(ApiClient api, string token)
{
    public Task<RestResponse> InviteRawAsync(Guid projectId, ProjectInvitationInput invitation, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(Request(projectId).AddJsonBody(invitation)), cancellationToken);

    public async Task<ProjectInvitation> InviteAsync(
        Guid projectId, ProjectInvitationInput invitation, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        var response = await InviteRawAsync(projectId, invitation, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/invitations '{invitation.Email}': {response.Content}");
        return ApiClient.Deserialize<ProjectInvitation>(response);
    }

    private static RestRequest Request(Guid projectId) => new($"/api/v1/projects/{projectId:D}/invitations", Method.Post);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
