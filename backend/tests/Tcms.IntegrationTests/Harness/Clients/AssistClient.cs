using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The person-facing operations of plan 039 as the bearer of <paramref name="token"/> (<c>string.Empty</c> for anonymous):
/// <c>GET /assist</c>, <c>POST /assist/sessions</c> and <c>/me/assistants/current</c>.
/// </summary>
public sealed class AssistClient(ApiClient api, string token)
{
    public Task<RestResponse> StatusRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/assist")), cancellationToken);

    public async Task<AssistStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var response = await StatusRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/assist: {response.Content}");
        return ApiClient.Deserialize<AssistStatus>(response);
    }

    /// <summary><c>POST /assist/sessions</c>; a null <paramref name="projectId"/> is left out of the body.</summary>
    public Task<RestResponse> OpenSessionRawAsync(string? projectId, CancellationToken cancellationToken)
    {
        var body = projectId is null ? "{}" : $$"""{"projectId":"{{projectId}}"}""";
        return api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/assist/sessions", Method.Post).AddStringBody(body, ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> CurrentRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/assistants/current")), cancellationToken);

    public Task<RestResponse> RevokeCurrentRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/assistants/current", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}

/// <summary><c>/api/v1/projects/{projectId}/server-agent</c>, as the bearer of <paramref name="token"/>.</summary>
public sealed class ServerAgentClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/server-agent")), cancellationToken);

    public async Task<ServerAgent> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET …/server-agent: {response.Content}");
        return ApiClient.Deserialize<ServerAgent>(response);
    }

    /// <summary><c>PUT …/server-agent</c> member by member, so <c>apiKey</c> can be left out.</summary>
    public Task<RestResponse> SaveRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/server-agent", Method.Put)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> RemoveRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/server-agent", Method.Delete)), cancellationToken);

    public Task<RestResponse> CheckRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/server-agent/check", Method.Post)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}

/// <summary><c>/api/v1/projects/{projectId}/ai-jobs</c>, as the bearer of <paramref name="token"/>.</summary>
public sealed class AiJobClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/ai-jobs");
        foreach (var (name, value) in query)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<AiJobPage> ListAsync(Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] query)
    {
        var response = await ListRawAsync(projectId, cancellationToken, query);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET …/ai-jobs: {response.Content}");
        return ApiClient.Deserialize<AiJobPage>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-jobs/{jobId:D}")), cancellationToken);

    public Task<RestResponse> CancelRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        ActAsync(projectId, jobId, "cancel", cancellationToken);

    public Task<RestResponse> RetryRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        ActAsync(projectId, jobId, "retry", cancellationToken);

    public Task<RestResponse> ClaimRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        ActAsync(projectId, jobId, "claim", cancellationToken);

    private Task<RestResponse> ActAsync(Guid projectId, Guid jobId, string verb, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-jobs/{jobId:D}/{verb}", Method.Post)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}

/// <summary>Plays the gateway: <c>/api/v1/assist/gateway/**</c> with <paramref name="secret"/> as the bearer.</summary>
public sealed class GatewayClient(ApiClient api, string secret)
{
    public Task<RestResponse> ModelsRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/assist/gateway/models")), cancellationToken);

    public Task<RestResponse> ClaimRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/assist/gateway/jobs/claim", Method.Post)), cancellationToken);

    /// <summary>A result report for <paramref name="leaseId"/>, which is text so that a malformed one can be sent.</summary>
    public Task<RestResponse> ReportRawAsync(string leaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/assist/gateway/leases/{leaseId}/result", Method.Post)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    private RestRequest Authorized(RestRequest request) =>
        secret.Length > 0 ? request.AddHeader("Authorization", $"Bearer {secret}") : request;
}
