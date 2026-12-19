using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/teams</c>: the org chart's teams and their staffing, as the bearer of <paramref name="token"/>.</summary>
public sealed class TeamClient(ApiClient api, string token)
{
    public async Task<IReadOnlyList<Team>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(new RestRequest("/api/v1/teams")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/teams: {response.Content}");
        return ApiClient.Deserialize<List<Team>>(response);
    }

    public Task<RestResponse> CreateRawAsync(TeamInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/teams", Method.Post).AddJsonBody(input)), cancellationToken);

    public async Task<Team> CreateAsync(TeamInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/teams '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<Team>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid teamId, TeamInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/teams/{teamId:D}", Method.Put).AddJsonBody(input)), cancellationToken);

    public async Task<Team> UpdateAsync(Guid teamId, TeamInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(teamId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/teams/{teamId}: {response.Content}");
        return ApiClient.Deserialize<Team>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid teamId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/teams/{teamId:D}", Method.Delete)), cancellationToken);

    public Task<RestResponse> PutMemberRawAsync(Guid teamId, Guid userId, TeamMemberInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/teams/{teamId:D}/members/{userId:D}", Method.Put).AddJsonBody(input)),
            cancellationToken);

    /// <summary>The staffing PUT with a body as written, for a body no <see cref="TeamMemberInput"/> can express (<c>{}</c>).</summary>
    public Task<RestResponse> PutMemberRawAsync(Guid teamId, Guid userId, string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/teams/{teamId:D}/members/{userId:D}", Method.Put).AddStringBody(jsonBody, ContentType.Json)),
            cancellationToken);

    public async Task<Team> PutMemberAsync(
        Guid teamId, Guid userId, TeamMemberInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await PutMemberRawAsync(teamId, userId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/teams/{teamId}/members/{userId}: {response.Content}");
        return ApiClient.Deserialize<Team>(response);
    }

    public Task<RestResponse> RemoveMemberRawAsync(Guid teamId, Guid userId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/teams/{teamId:D}/members/{userId:D}", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
