using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/suites</c>: the flat list, one suite, create, rename, delete and the status ladder whose
/// moves open and close a suite's review (plan 026 Q6, plan 027 Q1). Plan 027 B2 ports them.
/// </summary>
/// <remarks>
/// A <see cref="SuiteInput"/> is sent with its absent members left out, not as <c>null</c>: the endpoint reads an absent
/// <c>tagRules</c>, <c>caseIds</c> or condition list as "leave it alone" and an empty one as "clear it", and what the
/// Java tests sent was the JSON they wrote by hand.
/// </remarks>
public sealed class SuiteClient(ApiClient api, string token)
{
    private static readonly JsonSerializerOptions Sent = new(TcmsJson.Options) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(SuitesOf(projectId))), cancellationToken);

    public async Task<IReadOnlyList<Suite>> ListAsync(Guid projectId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {SuitesOf(projectId)}: {response.Content}");
        return ApiClient.Deserialize<List<Suite>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(SuiteOf(projectId, suiteId))), cancellationToken);

    public async Task<Suite> GetAsync(Guid projectId, Guid suiteId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, suiteId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {SuiteOf(projectId, suiteId)}: {response.Content}");
        return ApiClient.Deserialize<Suite>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, SuiteInput input, string? idempotencyKey, CancellationToken cancellationToken) =>
        CreateRawAsync(projectId, JsonSerializer.Serialize(input, Sent), idempotencyKey, cancellationToken);

    public Task<RestResponse> CreateRawAsync(Guid projectId, string body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest(SuitesOf(projectId), Method.Post).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<Suite> CreateAsync(
        Guid projectId, SuiteInput input, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, input, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {SuitesOf(projectId)} {input.Name}: {response.Content}");
        return ApiClient.Deserialize<Suite>(response);
    }

    public Task<RestResponse> UpdateRawAsync(
        Guid projectId, Guid suiteId, SuiteInput input, string? ifMatch, CancellationToken cancellationToken) =>
        UpdateRawAsync(projectId, suiteId, JsonSerializer.Serialize(input, Sent), ifMatch, cancellationToken);

    public Task<RestResponse> UpdateRawAsync(
        Guid projectId, Guid suiteId, string body, string? ifMatch, CancellationToken cancellationToken)
    {
        var request = new RestRequest(SuiteOf(projectId, suiteId), Method.Patch).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(Authorized(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch)), cancellationToken);
    }

    public async Task<Suite> UpdateAsync(
        Guid projectId, Guid suiteId, SuiteInput input, string? ifMatch, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(projectId, suiteId, input, ifMatch, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH {SuiteOf(projectId, suiteId)} {input.Name}: {response.Content}");
        return ApiClient.Deserialize<Suite>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(SuiteOf(projectId, suiteId), Method.Delete)), cancellationToken);

    public async Task DeleteAsync(Guid projectId, Guid suiteId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await DeleteRawAsync(projectId, suiteId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"DELETE {SuiteOf(projectId, suiteId)}: {response.Content}");
    }

    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid suiteId, SuiteStatusInput input, CancellationToken cancellationToken) =>
        PutStatusAsync(projectId, suiteId, JsonSerializer.Serialize(input, TcmsJson.Options), cancellationToken);

    /// <summary>The status as a string, so a value outside the contract's enum can be sent.</summary>
    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid suiteId, string status, CancellationToken cancellationToken) =>
        PutStatusAsync(projectId, suiteId, $$"""{"status":"{{status}}"}""", cancellationToken);

    public async Task<Suite> SetStatusAsync(
        Guid projectId, Guid suiteId, SuiteStatusInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await SetStatusRawAsync(projectId, suiteId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/suites/{suiteId}/status {input.Status}: {response.Content}");
        return ApiClient.Deserialize<Suite>(response);
    }

    /// <summary><c>GET …/suites/{suiteId}/history</c> with the query parameters given (plan 028 B7).</summary>
    public Task<RestResponse> HistoryRawAsync(
        Guid projectId, Guid suiteId, CancellationToken cancellationToken, params (string Name, string Value)[] parameters)
    {
        var request = new RestRequest($"{SuiteOf(projectId, suiteId)}/history");
        foreach (var (name, value) in parameters)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<SuiteHistoryResponse> HistoryAsync(
        Guid projectId, Guid suiteId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await HistoryRawAsync(projectId, suiteId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {SuiteOf(projectId, suiteId)}/history: {response.Content}");
        return ApiClient.Deserialize<SuiteHistoryResponse>(response);
    }

    private Task<RestResponse> PutStatusAsync(Guid projectId, Guid suiteId, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{SuiteOf(projectId, suiteId)}/status", Method.Put).AddStringBody(body, ContentType.Json)),
            cancellationToken);

    private static string SuitesOf(Guid projectId) => $"/api/v1/projects/{projectId:D}/suites";

    private static string SuiteOf(Guid projectId, Guid suiteId) => $"{SuitesOf(projectId)}/{suiteId:D}";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
