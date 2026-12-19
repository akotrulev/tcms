using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// The project list, one project, its archive and colour, and its two vocabularies — the Java <c>ProjectController</c>. The
/// caller is the session's subject and the company the session's, never a parameter. Each gate is the service's
/// (<see cref="ProjectGate"/> over <see cref="IProjectAccess"/>, plan 026 D41), because two of them are not a constant
/// permission: a create names no project, and a classification write reads its key from the dimension row.
/// </summary>
public static class ProjectEndpoints
{
    private const string Values = "/projects/{projectId:guid}/classification/values";

    public static RouteGroupBuilder MapProjectEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects", ListAsync);
        api.MapPost("/projects", CreateAsync);
        api.MapGet("/projects/{projectId:guid}", DetailAsync);
        api.MapPut("/projects/{projectId:guid}/archive", SetArchivedAsync);
        api.MapPut("/projects/{projectId:guid}/color", SetColorAsync);
        api.MapGet("/projects/{projectId:guid}/classification", ClassificationAsync);
        api.MapPost(Values, CreateValueAsync);
        api.MapPut(Values + "/{valueId:guid}", UpdateValueAsync);
        api.MapDelete(Values + "/{valueId:guid}", RetireValueAsync);
        api.MapGet("/projects/{projectId:guid}/statuses", StatusesAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(HttpContext http, ProjectService projects, CancellationToken cancellationToken) =>
        Results.Ok(await projects.ListVisibleAsync(http.User.UserId(), cancellationToken));

    /// <remarks>
    /// The contract's <c>firstManagerId</c> is accepted and ignored until plan 034 B4: <see cref="ProjectBody"/> has no
    /// member for it, so no first Manager is granted yet.
    /// </remarks>
    internal static async Task<IResult> CreateAsync(
        ProjectBody body, HttpContext http, ProjectWriteService writes, CancellationToken cancellationToken) =>
        await writes.CreateAsync(http.User.UserId(), body, cancellationToken) switch
        {
            ProjectWrite.Created created => Results.Created($"/api/v1/projects/{created.View.Id:D}", created.View),
            ProjectWrite.Forbidden => ProblemResults.Forbidden(
                "You do not have permission to create projects in this company.", "project:create", ProblemScope.COMPANY),
            var outcome => Render(outcome, "You do not have permission to create projects in this company."),
        };

    internal static async Task<IResult> DetailAsync(
        Guid projectId, HttpContext http, ProjectService projects, CancellationToken cancellationToken) =>
        await projects.FindVisibleAsync(http.User.UserId(), projectId, cancellationToken) is { } project
            ? Results.Ok(project)
            : Results.NotFound();

    /// <summary>The refusal is in the words of what the caller pressed — Archive — not the settings screen's (same key).</summary>
    internal static async Task<IResult> SetArchivedAsync(
        Guid projectId, ProjectArchiveBody? body, HttpContext http, ProjectWriteService writes, CancellationToken cancellationToken) =>
        Render(
            await writes.SetArchivedAsync(http.User.UserId(), projectId, body, cancellationToken),
            "You do not have permission to archive this project.");

    internal static async Task<IResult> SetColorAsync(
        Guid projectId, ProjectColorBody? body, HttpContext http, ProjectWriteService writes, CancellationToken cancellationToken) =>
        Render(
            await writes.SetColorAsync(http.User.UserId(), projectId, body, cancellationToken),
            "You do not have permission to change this project's colour.");

    internal static async Task<IResult> ClassificationAsync(
        Guid projectId, HttpContext http, ProjectConfigurationService configuration, CancellationToken cancellationToken) =>
        await configuration.FindClassificationAsync(http.User.UserId(), projectId, cancellationToken) is { } dimensions
            ? Results.Ok(dimensions)
            : Results.NotFound();

    internal static async Task<IResult> StatusesAsync(
        Guid projectId, HttpContext http, ProjectConfigurationService configuration, CancellationToken cancellationToken) =>
        await configuration.FindStatusesAsync(http.User.UserId(), projectId, cancellationToken) is { } statuses
            ? Results.Ok(statuses)
            : Results.NotFound();

    internal static async Task<IResult> CreateValueAsync(
        Guid projectId, ClassificationValueBody body, HttpContext http, ClassificationValueWriteService writes,
        CancellationToken cancellationToken) =>
        Render(await writes.CreateAsync(http.User.UserId(), projectId, body, cancellationToken));

    internal static async Task<IResult> UpdateValueAsync(
        Guid projectId, Guid valueId, ClassificationValueBody body, HttpContext http, ClassificationValueWriteService writes,
        CancellationToken cancellationToken) =>
        Render(await writes.UpdateAsync(http.User.UserId(), projectId, valueId, body, cancellationToken));

    internal static async Task<IResult> RetireValueAsync(
        Guid projectId, Guid valueId, HttpContext http, ClassificationValueWriteService writes, CancellationToken cancellationToken) =>
        Render(await writes.RetireAsync(http.User.UserId(), projectId, valueId, cancellationToken));

    internal static IResult Render(ProjectWrite outcome, string forbidden) => outcome switch
    {
        ProjectWrite.Created created => Results.Ok(created.View),
        ProjectWrite.Updated updated => Results.Ok(updated.View),
        ProjectWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        ProjectWrite.Forbidden => ProblemResults.Forbidden(forbidden, "project:settings", ProblemScope.PROJECT),
        ProjectWrite.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped project outcome {outcome.GetType().Name}."),
    };

    /// <summary>
    /// One mapping for the three vocabulary writes. The 403 names no key and no axis, deliberately: naming which gate failed
    /// would tell the caller which axis belongs to whom, and the next step is the same either way.
    /// </summary>
    internal static IResult Render(ClassificationWrite outcome) => outcome switch
    {
        ClassificationWrite.Created created => Results.Created((string?)null, created.View),
        ClassificationWrite.Updated updated => Results.Ok(updated.View),
        ClassificationWrite.Retired => Results.NoContent(),
        ClassificationWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        ClassificationWrite.HasChildren blocked => ProblemResults.Conflict(
            "Still in use",
            "Retire the values underneath this one first.",
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["children"] = [ChildrenSentence(blocked.Children)] }),
        ClassificationWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to edit this classification vocabulary."),
        ClassificationWrite.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped classification outcome {outcome.GetType().Name}."),
    };

    internal static string ChildrenSentence(int children) => children == 1
        ? "1 value sits under this one. Retire it first — retiring a whole branch at once would unclassify every case "
          + "beneath it with nothing on screen naming them."
        : $"{children} values sit under this one. Retire those first — retiring a whole branch at once would unclassify "
          + "every case beneath it with nothing on screen naming them.";
}
