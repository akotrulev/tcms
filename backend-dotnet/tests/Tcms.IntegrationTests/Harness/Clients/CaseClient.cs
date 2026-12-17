using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/cases</c>: the bulk path a case's status takes, and with it the case's review (plan 026
/// Q6), the create, read, edit and delete the suite composition tests drive (plan 027 Q1), and the filtered list (plan 027
/// Q2). Plan 027 B3, B4 and B6 port them.
/// </summary>
public sealed class CaseClient(ApiClient api, string token)
{
    /// <summary>
    /// <c>GET /projects/{projectId}/cases</c> with <paramref name="query"/>; a query that names no <c>size</c> asks for 200, so a
    /// page never hides a row from a test that is not about paging.
    /// </summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, CaseQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/cases");
        foreach (var pair in query.Pairs)
        {
            request.AddQueryParameter(pair.Key, pair.Value);
        }

        return api.ExecuteAsync(Authorized(query.Names("size") ? request : request.AddQueryParameter("size", "200")), cancellationToken);
    }

    public async Task<CasePageDto> ListAsync(Guid projectId, CaseQuery query, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, query, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/cases: {response.Content}");
        return ApiClient.Deserialize<CasePageDto>(response);
    }

    public Task<RestResponse> BulkRawAsync(Guid projectId, BulkOperation operation, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/bulk", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(operation, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<BulkResult> BulkAsync(Guid projectId, BulkOperation operation, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var response = await BulkRawAsync(projectId, operation, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/cases/bulk {operation.Action}: {response.Content}");
        return ApiClient.Deserialize<BulkResult>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, TestCaseInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<TestCase> CreateAsync(Guid projectId, TestCaseInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/cases {input.Title}: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}")), cancellationToken);

    public async Task<TestCase> GetAsync(Guid projectId, Guid caseId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, caseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/cases/{caseId}: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid projectId, Guid caseId, TestCaseInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}", Method.Patch)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    public async Task<TestCase> UpdateAsync(
        Guid projectId, Guid caseId, TestCaseInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await UpdateRawAsync(projectId, caseId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/projects/{projectId}/cases/{caseId} {input.Title}: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}", Method.Delete)), cancellationToken);

    public async Task DeleteAsync(Guid projectId, Guid caseId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await DeleteRawAsync(projectId, caseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"DELETE /api/v1/projects/{projectId}/cases/{caseId}: {response.Content}");
    }

    /// <summary>
    /// <c>POST /projects/{projectId}/cases</c> with <paramref name="body"/> as written, carrying <paramref name="idempotencyKey"/>
    /// when there is one (plan 027 Q3): a body that leaves a member out or sets it to <c>null</c> on purpose, which a typed input
    /// cannot say.
    /// </summary>
    public Task<RestResponse> CreateJsonRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken) =>
        CreateJsonRawAsync(projectId, body?.ToJson() ?? throw new ArgumentNullException(nameof(body)), idempotencyKey, cancellationToken);

    /// <summary>The same with the body text itself, for a body that is not a case at all.</summary>
    public Task<RestResponse> CreateJsonRawAsync(Guid projectId, string body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/cases", Method.Post).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<TestCase> CreateJsonAsync(
        Guid projectId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateJsonRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/cases: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    /// <summary>
    /// <c>PATCH /projects/{projectId}/cases/{caseId}</c> with <paramref name="body"/> as written and <paramref name="ifMatch"/>
    /// as the header's text when there is one (plan 027 Q3): the header is the client's to spell, quoted, weak or not a number.
    /// </summary>
    public Task<RestResponse> UpdateJsonRawAsync(
        Guid projectId, Guid caseId, CaseBody body, string? ifMatch, CancellationToken cancellationToken) =>
        UpdateJsonRawAsync(projectId, caseId, body?.ToJson() ?? throw new ArgumentNullException(nameof(body)), ifMatch, cancellationToken);

    public Task<RestResponse> UpdateJsonRawAsync(
        Guid projectId, Guid caseId, string body, string? ifMatch, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}", Method.Patch).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(Authorized(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch)), cancellationToken);
    }

    public async Task<TestCase> UpdateJsonAsync(
        Guid projectId, Guid caseId, CaseBody body, string? ifMatch, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateJsonRawAsync(projectId, caseId, body, ifMatch, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/projects/{projectId}/cases/{caseId}: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    /// <summary><c>PUT …/cases/{caseId}/quarantine</c> with <paramref name="body"/> as written (plan 027 Q4): the Java tests send <c>{"reason": …}</c> with no state.</summary>
    public Task<RestResponse> QuarantineRawAsync(Guid projectId, Guid caseId, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/quarantine", Method.Put).AddStringBody(body, ContentType.Json)),
            cancellationToken);

    public async Task<CaseFlake> QuarantineAsync(
        Guid projectId, Guid caseId, string body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await QuarantineRawAsync(projectId, caseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/cases/{caseId}/quarantine: {response.Content}");
        return ApiClient.Deserialize<CaseFlake>(response);
    }

    /// <summary><c>POST …/cases/{caseId}/clone</c> with <paramref name="body"/> as written and <paramref name="idempotencyKey"/> when there is one (plan 027 Q4).</summary>
    public Task<RestResponse> CloneRawAsync(
        Guid projectId, Guid caseId, string body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/clone", Method.Post).AddStringBody(body, ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<TestCase> CloneAsync(
        Guid projectId, Guid caseId, string body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CloneRawAsync(projectId, caseId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/projects/{projectId}/cases/{caseId}/clone: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    /// <summary><c>GET …/cases/{caseId}/versions</c> (plan 027 Q4).</summary>
    public Task<RestResponse> VersionsRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/versions")), cancellationToken);

    public async Task<IReadOnlyList<EntityVersion>> VersionsAsync(
        Guid projectId, Guid caseId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await VersionsRawAsync(projectId, caseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/cases/{caseId}/versions: {response.Content}");
        return ApiClient.Deserialize<List<EntityVersion>>(response);
    }

    /// <summary><c>GET …/cases/{caseId}/draft</c>: the caller's own buffer (plan 027 Q4).</summary>
    public Task<RestResponse> DraftRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/draft")), cancellationToken);

    public async Task<CaseDraftDto> DraftAsync(Guid projectId, Guid caseId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await DraftRawAsync(projectId, caseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/cases/{caseId}/draft: {response.Content}");
        return ApiClient.Deserialize<CaseDraftDto>(response);
    }

    /// <summary><c>PUT …/cases/{caseId}/draft</c> with <paramref name="body"/> as written: a fragment is the point (plan 027 Q4).</summary>
    public Task<RestResponse> BufferDraftRawAsync(Guid projectId, Guid caseId, string body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/draft", Method.Put).AddStringBody(body, ContentType.Json)),
            cancellationToken);

    public async Task<CaseDraftDto> BufferDraftAsync(
        Guid projectId, Guid caseId, string body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await BufferDraftRawAsync(projectId, caseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/cases/{caseId}/draft: {response.Content}");
        return ApiClient.Deserialize<CaseDraftDto>(response);
    }

    public Task<RestResponse> DiscardDraftRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/draft", Method.Delete)), cancellationToken);

    /// <summary><c>POST …/cases/{caseId}/attachments</c>, one multipart <c>file</c> part of <paramref name="content"/> (plan 027 Q4; Q6 owns the attachment tests).</summary>
    public Task<RestResponse> AttachRawAsync(
        Guid projectId, Guid caseId, string filename, string content, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(
                new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/attachments", Method.Post)
                    .AddFile("file", System.Text.Encoding.UTF8.GetBytes(content), filename, "application/pdf")),
            cancellationToken);

    /// <summary>Uploads and returns the new file's id; the upload must answer <c>201</c>.</summary>
    public async Task<Guid> AttachAsync(
        Guid projectId, Guid caseId, string filename, string content, CancellationToken cancellationToken)
    {
        var response = await AttachRawAsync(projectId, caseId, filename, content, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST …/cases/{caseId}/attachments {filename}: {response.Content}");
        return ApiClient.Deserialize<Attachment>(response).Id;
    }

    public Task<RestResponse> AttachmentContentRawAsync(Guid projectId, Guid caseId, Guid attachmentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/attachments/{attachmentId:D}/content")), cancellationToken);

    public Task<RestResponse> RemoveAttachmentRawAsync(Guid projectId, Guid caseId, Guid attachmentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/cases/{caseId:D}/attachments/{attachmentId:D}", Method.Delete)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
