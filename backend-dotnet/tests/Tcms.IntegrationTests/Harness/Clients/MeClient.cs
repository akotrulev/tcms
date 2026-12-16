using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/me</c>: the calling account, asked with <paramref name="token"/> (<c>string.Empty</c> for anonymous).</summary>
public sealed class MeClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me")), cancellationToken);

    public async Task<CurrentUser> GetAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/me: {response.Content}");
        return ApiClient.Deserialize<CurrentUser>(response);
    }

    /// <summary>The permissions held company-wide, or on <paramref name="projectId"/> when there is one.</summary>
    public Task<RestResponse> PermissionsRawAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/me/permissions");
        if (projectId is { } project)
        {
            request.AddQueryParameter("projectId", project.ToString("D"));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<EffectivePermissionsDto> PermissionsAsync(
        Guid? projectId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await PermissionsRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/me/permissions?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<EffectivePermissionsDto>(response);
    }

    /// <summary>The held keys, company-wide or on <paramref name="projectId"/>.</summary>
    public async Task<IReadOnlyList<string>> PermissionKeysAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var permissions = await PermissionsAsync(projectId, HttpStatusCode.OK, cancellationToken);
        return permissions.Permissions.Select(held => held.Key).ToList();
    }

    public Task<RestResponse> ChangePasswordRawAsync(PasswordChangeInput change, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/password", Method.Post).AddJsonBody(change)), cancellationToken);

    public Task<RestResponse> SignOutOthersRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/sign-out-others", Method.Post)), cancellationToken);

    public async Task<AuthResult> SignOutOthersAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await SignOutOthersRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/me/sign-out-others: {response.Content}");
        return ApiClient.Deserialize<AuthResult>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
