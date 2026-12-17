using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/conditions</c> (plan 027 Q6): the library read with its <c>type</c> and <c>q</c> filters, and the two writers. A body is
/// the text the test wrote, so a member can be left out or sent blank; the library comes back as the contract's <c>Condition</c>. Plan 027 B6 ports it.
/// </summary>
public sealed class ConditionClient(ApiClient api, string token)
{
    /// <summary><c>GET …/conditions</c> with <paramref name="query"/> bound as values, so <c>100%</c> goes out as <c>100%25</c>.</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] query)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/conditions");
        foreach (var (name, value) in query)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<IReadOnlyList<Condition>> ListAsync(
        Guid projectId, HttpStatusCode expected, CancellationToken cancellationToken, params (string Name, string Value)[] query)
    {
        var response = await ListRawAsync(projectId, cancellationToken, query);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/conditions: {response.Content}");
        return ApiClient.Deserialize<List<Condition>>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken) =>
        CreateRawAsync(projectId, body?.ToJson() ?? throw new ArgumentNullException(nameof(body)), cancellationToken);

    /// <summary>The same with the body text itself.</summary>
    public Task<RestResponse> CreateRawAsync(Guid projectId, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/conditions", Method.Post).AddStringBody(body, ContentType.Json)),
            cancellationToken);

    public async Task<Condition> CreateAsync(Guid projectId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/conditions: {response.Content}");
        return ApiClient.Deserialize<Condition>(response);
    }

    /// <summary><c>PUT …/conditions/{conditionId}</c> with <paramref name="ifMatch"/> as the header's value, none when it is null.</summary>
    public Task<RestResponse> UpdateRawAsync(Guid projectId, Guid conditionId, long? ifMatch, CaseBody body, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/conditions/{conditionId:D}", Method.Put)
            .AddStringBody(body?.ToJson() ?? throw new ArgumentNullException(nameof(body)), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(ifMatch is { } version ? request.AddHeader("If-Match", version.ToString(System.Globalization.CultureInfo.InvariantCulture)) : request),
            cancellationToken);
    }

    public async Task<Condition> UpdateAsync(
        Guid projectId, Guid conditionId, long? ifMatch, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(projectId, conditionId, ifMatch, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/conditions/{conditionId}: {response.Content}");
        return ApiClient.Deserialize<Condition>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
