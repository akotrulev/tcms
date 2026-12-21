using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// <c>GET /projects/{id}/github-connections</c>, <c>POST|DELETE …/repositories/{id}/github-connection</c> as the bearer of <paramref name="token"/>
/// (<c>string.Empty</c> for anonymous).
/// </summary>
public sealed class GithubConnectionClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/github-connections")), cancellationToken);

    public async Task<IReadOnlyList<GithubConnection>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/github-connections: {response.Content}");
        return ApiClient.Deserialize<List<GithubConnection>>(response);
    }

    public Task<RestResponse> ConnectRawAsync(Guid projectId, Guid repositoryId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Path(projectId, repositoryId), Method.Post)), cancellationToken);

    public async Task<GithubConnectionSecret> ConnectAsync(
        Guid projectId, Guid repositoryId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ConnectRawAsync(projectId, repositoryId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Path(projectId, repositoryId)}: {response.Content}");
        return ApiClient.Deserialize<GithubConnectionSecret>(response);
    }

    public Task<RestResponse> DisconnectRawAsync(Guid projectId, Guid repositoryId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Path(projectId, repositoryId), Method.Delete)), cancellationToken);

    /// <summary>The operation called <paramref name="operation"/> — <c>list</c>, <c>connect</c> or <c>disconnect</c> — as this bearer.</summary>
    public Task<RestResponse> AttemptAsync(string operation, Guid projectId, Guid repositoryId, CancellationToken cancellationToken) => operation switch
    {
        "list" => ListRawAsync(projectId, cancellationToken),
        "connect" => ConnectRawAsync(projectId, repositoryId, cancellationToken),
        "disconnect" => DisconnectRawAsync(projectId, repositoryId, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "No such operation."),
    };

    private static string Path(Guid projectId, Guid repositoryId) =>
        $"/api/v1/projects/{projectId:D}/repositories/{repositoryId:D}/github-connection";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}

/// <summary>
/// <c>POST /hooks/github/{hookId}</c>: what GitHub sends, with no bearer token — the signature is the credential. The body goes out as the exact
/// bytes given, so what a test signs is what the route reads.
/// </summary>
public sealed class GithubDeliveryClient(ApiClient api)
{
    public Task<RestResponse> PostRawAsync(
        string path,
        string eventName,
        string body,
        string? signature,
        string? contentType,
        CancellationToken cancellationToken,
        params (string Name, string Value)[] extraHeaders)
    {
        ArgumentNullException.ThrowIfNull(extraHeaders);
        var content = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(body));
        if (contentType is not null)
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        var request = new RestRequest(path, Method.Post).AddHeader("X-GitHub-Event", eventName);
        if (signature is not null)
        {
            request.AddHeader("X-Hub-Signature-256", signature);
        }

        foreach (var (name, value) in extraHeaders)
        {
            request.AddHeader(name, value);
        }

        return api.ExecuteAsync(request.Carrying(content), cancellationToken);
    }
}
