using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Integration.GitHub;

/// <summary>
/// <c>listGithubConnections</c>, <c>connectGithub</c>, <c>disconnectGithub</c> (plan 038). The gate is the service's
/// (<see cref="ProjectScope"/>): <c>404</c> for a project the caller cannot see or a repository of another project, <c>403</c> naming
/// <c>project:settings</c>.
/// </summary>
public static class GitHubConnectionEndpoints
{
    private const string Connections = "/projects/{projectId:guid}/github-connections";
    private const string Connection = "/projects/{projectId:guid}/repositories/{repositoryId:guid}/github-connection";

    public static RouteGroupBuilder MapGitHubConnectionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Connections, ListAsync);
        api.MapPost(Connection, ConnectAsync);
        api.MapDelete(Connection, DisconnectAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, GitHubConnectionService connections, CancellationToken cancellationToken)
    {
        var read = await connections.ListAsync(http.User.UserId(), projectId, cancellationToken);
        return read.Gate switch
        {
            ProjectScope.Gate.Unreachable => Results.NotFound(),
            ProjectScope.Gate.Denied => Denied(),
            _ => Results.Ok(read.Value),
        };
    }

    internal static async Task<IResult> ConnectAsync(
        Guid projectId, Guid repositoryId, HttpContext http, GitHubConnectionService connections, CancellationToken cancellationToken) =>
        Render(await connections.ConnectAsync(http.User.UserId(), projectId, repositoryId, cancellationToken), projectId);

    internal static async Task<IResult> DisconnectAsync(
        Guid projectId, Guid repositoryId, HttpContext http, GitHubConnectionService connections, CancellationToken cancellationToken) =>
        Render(await connections.DisconnectAsync(http.User.UserId(), projectId, repositoryId, cancellationToken), projectId);

    internal static IResult Render(GitHubConnectionWrite outcome, Guid projectId) => outcome switch
    {
        GitHubConnectionWrite.Shown { Created: true } shown =>
            Results.Created($"/api/v1/projects/{projectId:D}/github-connections", shown.Secret),
        GitHubConnectionWrite.Shown shown => Results.Ok(shown.Secret),
        GitHubConnectionWrite.Disconnected => Results.NoContent(),
        GitHubConnectionWrite.NotFound => Results.NotFound(),
        GitHubConnectionWrite.Forbidden => Denied(),
        _ => throw new InvalidOperationException($"An unmapped GitHub connection outcome: {outcome.GetType().Name}."),
    };

    private static IResult Denied() => ProblemResults.Forbidden(
        "You do not have permission to change this project's GitHub connections.", GitHubConnectionService.Manage, ProblemScope.PROJECT);
}
