using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary><c>/projects/{projectId}/repositories</c> — the Java <c>ProjectRepoController</c>: read with <c>project:read</c>, write with <c>project:settings</c>.</summary>
public static class ProjectRepoEndpoints
{
    private const string Repositories = "/projects/{projectId:guid}/repositories";

    public static RouteGroupBuilder MapProjectRepoEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Repositories, ListAsync);
        api.MapPost(Repositories, AddAsync);
        api.MapPatch(Repositories + "/{repositoryId:guid}", UpdateAsync);
        api.MapDelete(Repositories + "/{repositoryId:guid}", DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ProjectRepoService repositories, CancellationToken cancellationToken) =>
        await repositories.ListAsync(http.User.UserId(), projectId, cancellationToken) switch
        {
            ProjectRepoService.ListRead.Allowed allowed => Results.Ok(allowed.Views),
            ProjectRepoService.ListRead.Denied => ProblemResults.Forbidden(
                "You do not have permission to read this project.", "project:read", ProblemScope.PROJECT),
            _ => Results.NotFound(),
        };

    internal static async Task<IResult> AddAsync(
        Guid projectId, ProjectRepoBody? body, HttpContext http, ProjectRepoService repositories,
        CancellationToken cancellationToken) =>
        await repositories.AddAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            RepoWrite.Created created => Results.Created(
                $"/api/v1/projects/{projectId:D}/repositories/{created.View.Id:D}", created.View),
            var outcome => Render(outcome),
        };

    internal static async Task<IResult> UpdateAsync(
        Guid projectId, Guid repositoryId, ProjectRepoBody? body, HttpContext http, ProjectRepoService repositories,
        CancellationToken cancellationToken) =>
        Render(await repositories.UpdateAsync(http.User.UserId(), projectId, repositoryId, body, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid repositoryId, HttpContext http, ProjectRepoService repositories, CancellationToken cancellationToken) =>
        Render(await repositories.DeleteAsync(http.User.UserId(), projectId, repositoryId, cancellationToken));

    internal static IResult Render(RepoWrite outcome) => outcome switch
    {
        RepoWrite.Created created => Results.Ok(created.View),
        RepoWrite.Updated updated => Results.Ok(updated.View),
        RepoWrite.Deleted => Results.NoContent(),
        RepoWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RepoWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to change this project's settings.", "project:settings", ProblemScope.PROJECT),
        RepoWrite.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped repository outcome {outcome.GetType().Name}."),
    };
}
