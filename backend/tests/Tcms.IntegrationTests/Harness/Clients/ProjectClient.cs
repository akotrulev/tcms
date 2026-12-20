using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects</c>: the projects the bearer of <paramref name="token"/> can see, one of them, its members, and
/// the project's own writes and vocabularies — create, archive, colour, settings, statuses (plan 026 Q5) — and the settings
/// read and the review impact (plan 026 Q6).
/// </summary>
/// <remarks>
/// Bodies are written with <see cref="TcmsJson.Options"/>, so an enum goes as its contract string (<c>project-5</c>,
/// <c>RE_REVIEW</c>). A raw overload taking JSON text sends what no contract record can express: an absent field, a
/// value outside an enum, a field the contract does not have.
/// </remarks>
public sealed class ProjectClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    public async Task<Tcms.Http.Contract.Project> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}: {response.Content}");
        return ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
    }

    /// <summary>Reads the project <paramref name="times"/> times and returns every answer, in order.</summary>
    public async Task<IReadOnlyList<RestResponse>> GetRawRepeatedlyAsync(Guid projectId, int times, CancellationToken cancellationToken)
    {
        var responses = new List<RestResponse>();
        foreach (var _ in Enumerable.Range(0, times))
        {
            responses.Add(await GetRawAsync(projectId, cancellationToken));
        }

        return responses;
    }

    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/projects")), cancellationToken);

    /// <summary>The projects the caller can see; an empty list is a real answer.</summary>
    public async Task<IReadOnlyList<Tcms.Http.Contract.Project>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects: {response.Content}");
        return ApiClient.Deserialize<List<Tcms.Http.Contract.Project>>(response);
    }

    public Task<RestResponse> CreateRawAsync(ProjectInput input, CancellationToken cancellationToken) =>
        CreateRawAsync(JsonSerializer.Serialize(input, TcmsJson.Options), cancellationToken);

    /// <summary><c>POST /projects</c> with <paramref name="jsonBody"/> as written.</summary>
    public Task<RestResponse> CreateRawAsync(string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/projects", Method.Post).AddStringBody(jsonBody, ContentType.Json)), cancellationToken);

    public async Task<Tcms.Http.Contract.Project> CreateAsync(ProjectInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects '{input.Key}': {response.Content}");
        return ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
    }

    public Task<RestResponse> ArchiveRawAsync(Guid projectId, ProjectArchiveInput input, CancellationToken cancellationToken) =>
        ArchiveRawAsync(projectId, JsonSerializer.Serialize(input, TcmsJson.Options), cancellationToken);

    /// <summary><c>PUT /projects/{id}/archive</c> with <paramref name="jsonBody"/> as written (<c>{}</c> has no <c>archived</c>).</summary>
    public Task<RestResponse> ArchiveRawAsync(Guid projectId, string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/archive", Method.Put).AddStringBody(jsonBody, ContentType.Json)),
            cancellationToken);

    public async Task<Tcms.Http.Contract.Project> ArchiveAsync(
        Guid projectId, ProjectArchiveInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ArchiveRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/archive: {response.Content}");
        return ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
    }

    public Task<RestResponse> SetColorRawAsync(Guid projectId, ProjectColorUpdate input, CancellationToken cancellationToken) =>
        SetColorRawAsync(projectId, JsonSerializer.Serialize(input, TcmsJson.Options), cancellationToken);

    /// <summary><c>PUT /projects/{id}/color</c> with <paramref name="jsonBody"/> as written — a colour outside the eight, or none.</summary>
    public Task<RestResponse> SetColorRawAsync(Guid projectId, string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/color", Method.Put).AddStringBody(jsonBody, ContentType.Json)),
            cancellationToken);

    public async Task<Tcms.Http.Contract.Project> SetColorAsync(
        Guid projectId, ProjectColorUpdate input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await SetColorRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/color: {response.Content}");
        return ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
    }

    public Task<RestResponse> UpdateSettingsRawAsync(Guid projectId, ProjectSettingsUpdate input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/settings", Method.Put)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    /// <summary><c>PUT /projects/{id}/settings</c> with the review settings of <paramref name="input"/> (plan 026 Q6).</summary>
    public Task<RestResponse> UpdateSettingsRawAsync(Guid projectId, ReviewSettingsDto input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/settings", Method.Put)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    /// <summary><c>PUT /projects/{id}/settings</c> member by member, so a setting can be left out (plan 032 Q1).</summary>
    public Task<RestResponse> SaveSettingsRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/settings", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<ProjectSettings> UpdateSettingsAsync(
        Guid projectId, ReviewSettingsDto input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateSettingsRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/settings: {response.Content}");
        return ApiClient.Deserialize<ProjectSettings>(response);
    }

    public Task<RestResponse> SettingsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/settings")), cancellationToken);

    /// <summary>The project's settings — the defaults when nobody has configured it.</summary>
    public async Task<ProjectSettings> SettingsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await SettingsRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/settings: {response.Content}");
        return ApiClient.Deserialize<ProjectSettings>(response);
    }

    public Task<RestResponse> ReviewImpactRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/settings/review-impact")), cancellationToken);

    /// <summary>What a change to the review settings would land on, read now.</summary>
    public async Task<ReviewImpact> ReviewImpactAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ReviewImpactRawAsync(projectId, cancellationToken);
        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/settings/review-impact: {response.Content}");
        return ApiClient.Deserialize<ReviewImpact>(response);
    }

    public Task<RestResponse> StatusesRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/statuses")), cancellationToken);

    /// <summary>The project's execution statuses, in the order served.</summary>
    public async Task<IReadOnlyList<CaseStatus>> StatusesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await StatusesRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/statuses: {response.Content}");
        return ApiClient.Deserialize<List<CaseStatus>>(response);
    }

    public Task<RestResponse> MembersRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/members")), cancellationToken);

    /// <summary>Who can be given work on <paramref name="projectId"/>, in the order the server sends them.</summary>
    public async Task<IReadOnlyList<UserRef>> MembersAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await MembersRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/members: {response.Content}");
        return ApiClient.Deserialize<List<UserRef>>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
