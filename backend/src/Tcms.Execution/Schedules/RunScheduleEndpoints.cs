using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.Schedules;

/// <summary>A project's run schedules — the Java <c>RunScheduleController</c>. The gates are <see cref="RunScheduleService"/>'s.</summary>
public static class RunScheduleEndpoints
{
    private const string Schedules = "/projects/{projectId:guid}/run-schedules";
    private const string Schedule = Schedules + "/{scheduleId:guid}";

    public static RouteGroupBuilder MapRunScheduleEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Schedules, ListAsync);
        api.MapPost(Schedules, CreateAsync);
        api.MapGet(Schedule, ReadAsync);
        api.MapPut(Schedule, UpdateAsync);
        api.MapDelete(Schedule, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, RunScheduleService schedules, CancellationToken cancellationToken) =>
        await schedules.ListAsync(http.User.UserId(), projectId, cancellationToken) is { } list
            ? Results.Ok(list)
            : Results.NotFound();

    internal static async Task<IResult> ReadAsync(
        Guid projectId, Guid scheduleId, HttpContext http, RunScheduleService schedules, CancellationToken cancellationToken) =>
        await schedules.ReadAsync(http.User.UserId(), projectId, scheduleId, cancellationToken) is { } schedule
            ? Results.Ok(schedule)
            : Results.NotFound();

    internal static async Task<IResult> CreateAsync(
        Guid projectId, RunScheduleBody body, HttpContext http, RunScheduleService schedules, CancellationToken cancellationToken) =>
        Answer(projectId, await schedules.CreateAsync(http.User.UserId(), projectId, body, cancellationToken));

    internal static async Task<IResult> UpdateAsync(
        Guid projectId,
        Guid scheduleId,
        RunScheduleBody body,
        HttpContext http,
        RunScheduleService schedules,
        CancellationToken cancellationToken) =>
        Answer(projectId, await schedules.UpdateAsync(http.User.UserId(), projectId, scheduleId, body, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid scheduleId, HttpContext http, RunScheduleService schedules, CancellationToken cancellationToken) =>
        Answer(projectId, await schedules.DeleteAsync(http.User.UserId(), projectId, scheduleId, cancellationToken));

    /// <summary>The one mapping for every write. The 403 names the act and no permission key.</summary>
    internal static IResult Answer(Guid projectId, RunScheduleWrite outcome) => outcome switch
    {
        RunScheduleWrite.Created created => Results.Created(
            $"/api/v1/projects/{projectId:D}/run-schedules/{created.View.Id:D}", created.View),
        RunScheduleWrite.Updated updated => Results.Ok(updated.View),
        RunScheduleWrite.Deleted => Results.NoContent(),
        RunScheduleWrite.NotFound => Results.NotFound(),
        RunScheduleWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to create runs in this project, so you cannot set up a schedule that creates them for you."),
        RunScheduleWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RunScheduleWrite.Stale => ProblemResults.Conflict(
            "Somebody else saved first",
            "This schedule was changed while you were editing it. Reload it and make your change again."),
        _ => throw new InvalidOperationException($"Unmapped run-schedule outcome {outcome.GetType().Name}."),
    };
}
