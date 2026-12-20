using System.Net;
using System.Text;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/artifacts</c>: the artifact register and the files it holds (plan 029 Q2).</summary>
public sealed class ArtifactClient(ApiClient api, string token)
{
    /// <summary>The register; a null <paramref name="scope"/> or <paramref name="planId"/> is a parameter not sent.</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, string? scope, Guid? planId, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Register(projectId));
        if (scope is not null)
        {
            request.AddQueryParameter("scope", scope);
        }

        if (planId is not null)
        {
            request.AddQueryParameter("planId", planId.Value.ToString("D"));
        }

        return SendAsync(request, cancellationToken);
    }

    /// <summary>The project's own register; the read must answer <c>200</c>.</summary>
    public Task<IReadOnlyList<Artifact>> ListAsync(Guid projectId, CancellationToken cancellationToken) =>
        ReadAsync(projectId, null, null, cancellationToken);

    /// <summary>A plan's register, the project's rows inherited; the read must answer <c>200</c>.</summary>
    public Task<IReadOnlyList<Artifact>> ListForPlanAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        ReadAsync(projectId, "PLAN", planId, cancellationToken);

    /// <summary>The one row of the project's own register with this id.</summary>
    public async Task<Artifact> RowAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken)
    {
        var rows = await ListAsync(projectId, cancellationToken);
        return rows.SingleOrDefault(row => row.Id == artifactId)
            ?? throw new AssertionException($"no such row in the register of {projectId}: {artifactId}");
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Register(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(Keyed(request, idempotencyKey), cancellationToken);
    }

    /// <summary>Registers the artifact; the create must answer <c>201</c>.</summary>
    public async Task<Artifact> CreateAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Register(projectId)}: {response.Content}");
        return ApiClient.Deserialize<Artifact>(response);
    }

    public Task<RestResponse> EditRawAsync(Guid projectId, Guid artifactId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(
            new RestRequest(Entry(projectId, artifactId), Method.Patch).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid artifactId, string status, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Entry(projectId, artifactId)}/status", Method.Put)
                .AddStringBody(DocPageBodies.Status(status).ToJson(), ContentType.Json),
            cancellationToken);

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Entry(projectId, artifactId), Method.Delete), cancellationToken);

    /// <summary>
    /// The multipart registration as the SPA sends it: an <c>artifact</c> part of JSON, named <c>blob</c> as a browser names a
    /// <c>Blob</c>, and a <c>file</c> part.
    /// </summary>
    public Task<RestResponse> UploadRawAsync(
        Guid projectId, CaseBody artifact, string filename, string contentType, byte[] bytes, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        ArgumentNullException.ThrowIfNull(bytes);
        var request = new RestRequest($"{Register(projectId)}/files", Method.Post)
            .AddFile("artifact", Encoding.UTF8.GetBytes(artifact.ToJson()), "blob", "application/json")
            .AddFile("file", bytes, filename, contentType);
        return SendAsync(Keyed(request, idempotencyKey), cancellationToken);
    }

    /// <summary>The registration with its file read from <paramref name="content"/> as it is sent (plan 035 Q1).</summary>
    public Task<RestResponse> UploadStreamRawAsync(
        Guid projectId, CaseBody artifact, string filename, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        var form = StreamedContent.FileForm(filename, "application/octet-stream", content);
        form.Add(new StringContent(artifact.ToJson(), Encoding.UTF8, "application/json"), "artifact", "blob");
        return SendAsync(new RestRequest($"{Register(projectId)}/files", Method.Post).Carrying(form), cancellationToken);
    }

    /// <summary>Uploads <c>bytes of {filename}</c> as <paramref name="filename"/>; the registration must answer <c>201</c>.</summary>
    public async Task<Artifact> UploadAsync(Guid projectId, CaseBody artifact, string filename, CancellationToken cancellationToken)
    {
        var response = await UploadRawAsync(
            projectId, artifact, filename, "application/octet-stream", Encoding.UTF8.GetBytes($"bytes of {filename}"), null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Register(projectId)}/files {filename}: {response.Content}");
        return ApiClient.Deserialize<Artifact>(response);
    }

    public Task<RestResponse> ContentRawAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Entry(projectId, artifactId)}/content").AddOrUpdateHeader("Accept", "*/*"), cancellationToken);

    private static string Register(Guid projectId) => $"/api/v1/projects/{projectId:D}/artifacts";

    private static string Entry(Guid projectId, Guid artifactId) => $"{Register(projectId)}/{artifactId:D}";

    private static RestRequest Keyed(RestRequest request, string? idempotencyKey) =>
        idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey);

    private async Task<IReadOnlyList<Artifact>> ReadAsync(Guid projectId, string? scope, Guid? planId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, scope, planId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Register(projectId)}?scope={scope}&planId={planId}: {response.Content}");
        return ApiClient.Deserialize<List<Artifact>>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
