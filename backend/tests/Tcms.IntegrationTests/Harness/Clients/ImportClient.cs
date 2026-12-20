using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>The five <c>/api/v1/imports</c> operations (plan 030 Q3).</summary>
public sealed class ImportClient(ApiClient api, string token)
{
    private const string Imports = "/api/v1/imports";

    public Task<RestResponse> SourceProjectsRawAsync(ImportConnection connection, CancellationToken cancellationToken) =>
        PostRawAsync($"{Imports}/source-projects", connection, cancellationToken);

    public async Task<SourceProjectList> SourceProjectsAsync(ImportConnection connection, CancellationToken cancellationToken)
    {
        var response = await SourceProjectsRawAsync(connection, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST {Imports}/source-projects: {response.Content}");
        return ApiClient.Deserialize<SourceProjectList>(response);
    }

    public Task<RestResponse> PreviewRawAsync(ImportPreviewInput input, CancellationToken cancellationToken) =>
        PostRawAsync($"{Imports}/preview", input, cancellationToken);

    public async Task<ImportPreview> PreviewAsync(ImportPreviewInput input, CancellationToken cancellationToken)
    {
        var response = await PreviewRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST {Imports}/preview: {response.Content}");
        return ApiClient.Deserialize<ImportPreview>(response);
    }

    public Task<RestResponse> StartRawAsync(ImportInput input, CancellationToken cancellationToken) =>
        PostRawAsync(Imports, input, cancellationToken);

    /// <summary>Starts a run the server accepts: <c>202</c> and the row to poll.</summary>
    public async Task<ImportRun> StartAsync(ImportInput input, CancellationToken cancellationToken)
    {
        var response = await StartRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), $"POST {Imports}: {response.Content}");
        return ApiClient.Deserialize<ImportRun>(response);
    }

    public Task<RestResponse> ReportRawAsync(Guid importRunId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Imports}/{importRunId:D}")), cancellationToken);

    public async Task<ImportRun> ReportAsync(Guid importRunId, CancellationToken cancellationToken)
    {
        var response = await ReportRawAsync(importRunId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Imports}/{importRunId}: {response.Content}");
        return ApiClient.Deserialize<ImportRun>(response);
    }

    private Task<RestResponse> PostRawAsync<TBody>(string path, TBody body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest(path, Method.Post).AddStringBody(JsonSerializer.Serialize(body, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
