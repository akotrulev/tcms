using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

public static partial class ImportEndpoints
{
    private const string MayNotReadHere = "You do not have permission to read this project's imports.";

    private static void MapRuns(RouteGroupBuilder api)
    {
        api.MapGet("/imports", ListAsync);
        api.MapPost("/imports", StartAsync);
        api.MapGet("/imports/{importRunId:guid}", ReportAsync);
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ImportRunService runs, CancellationToken cancellationToken) =>
        Read(await runs.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> ReportAsync(
        Guid importRunId, HttpContext http, ImportRunService runs, CancellationToken cancellationToken) =>
        Read(await runs.ReportAsync(http.User.UserId(), importRunId, cancellationToken));

    /// <summary><c>202</c>, not <c>201</c>: the read takes minutes, so the answer is the row to poll.</summary>
    internal static Task<IResult> StartAsync(
        ImportStartBody body, HttpContext http, ImportRunService runs, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString();
        return AnsweringTheSourceAsync(async () =>
            Started(await runs.StartAsync(http.User.UserId(), body, key.Length == 0 ? null : key, cancellationToken)));
    }

    /// <summary>No <c>Location</c> on a replay: it answers about a run the caller already has.</summary>
    internal static IResult Started(TrackerGate<ImportStart> gate) => gate switch
    {
        TrackerGate<ImportStart>.Allowed { Value: ImportStart.Accepted accepted } =>
            Results.Accepted($"/api/v1/imports/{accepted.View.Id}", accepted.View),
        TrackerGate<ImportStart>.Allowed { Value: ImportStart.Replayed replayed } => Results.Ok(replayed.View),
        TrackerGate<ImportStart>.Allowed { Value: ImportStart.Invalid invalid } => ProblemResults.BadRequest(invalid.Errors),
        TrackerGate<ImportStart>.Allowed { Value: ImportStart.AlreadyImported refused } => ProblemResults.Conflict(
            "That project has already been imported",
            $"{refused.SourceProjectKey} has already been imported into this project. There is no delta import: re-importing "
            + "would try to create every issue a second time."),
        TrackerGate<ImportStart>.Denied => ProblemResults.Forbidden(MayNotImportHere, Permission, ProblemScope.PROJECT),
        _ => Results.NotFound(),
    };

    internal static IResult Read<T>(TrackerGate<T> gate) => gate switch
    {
        TrackerGate<T>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<T>.Denied => ProblemResults.Forbidden(MayNotReadHere, Permission, ProblemScope.PROJECT),
        _ => Results.NotFound(),
    };
}
