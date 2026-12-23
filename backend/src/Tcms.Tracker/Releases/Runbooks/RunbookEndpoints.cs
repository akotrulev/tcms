using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary><c>/projects/{projectId}/runbook</c> and <c>/runbook-tests/{testId}</c> (plan 045).</summary>
public static class RunbookEndpoints
{
    private const string OneRunbook = "/projects/{projectId}/runbook";
    private const string MayNotUse = "You do not have permission to work on this project's runbooks.";

    public static RouteGroupBuilder MapRunbookEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId}/runbooks", ListAsync);
        api.MapGet(OneRunbook, ReadAsync);
        api.MapPut(OneRunbook + "/notes", SetNotesAsync);
        api.MapPost(OneRunbook + "/tests", AddTestAsync);
        api.MapPut("/runbook-tests/{testId}", UpdateTestAsync);
        api.MapGet(OneRunbook + "/revisions", RevisionsAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, RunbookService runbooks, CancellationToken cancellationToken) =>
        Answer(await runbooks.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> ReadAsync(
        Guid projectId, Guid? areaId, HttpContext http, RunbookService runbooks, CancellationToken cancellationToken) =>
        Answer(await runbooks.ReadAsync(http.User.UserId(), projectId, areaId, cancellationToken));

    internal static async Task<IResult> SetNotesAsync(
        Guid projectId,
        Guid? areaId,
        RunbookNotesBody? body,
        HttpContext http,
        RunbookService runbooks,
        CancellationToken cancellationToken) =>
        Answer(await runbooks.SetNotesAsync(http.User.UserId(), projectId, areaId, body, cancellationToken));

    internal static async Task<IResult> AddTestAsync(
        Guid projectId,
        Guid? areaId,
        RunbookTestBody? body,
        HttpContext http,
        RunbookService runbooks,
        CancellationToken cancellationToken) =>
        Answer(await runbooks.AddTestAsync(http.User.UserId(), projectId, areaId, body, cancellationToken));

    internal static async Task<IResult> UpdateTestAsync(
        Guid testId,
        RunbookTestBody? body,
        HttpContext http,
        RunbookService runbooks,
        CancellationToken cancellationToken) =>
        Answer(await runbooks.UpdateTestAsync(http.User.UserId(), testId, body, cancellationToken));

    internal static async Task<IResult> RevisionsAsync(
        Guid projectId,
        Guid? areaId,
        Guid? testId,
        HttpContext http,
        RunbookService runbooks,
        CancellationToken cancellationToken) =>
        Answer(await runbooks.RevisionsAsync(http.User.UserId(), projectId, areaId, testId, cancellationToken));

    /// <summary>The one mapping of the runbook's outcomes.</summary>
    internal static IResult Answer(TrackerGate<RunbookOutcome> gate) => gate switch
    {
        TrackerGate<RunbookOutcome>.Allowed allowed => allowed.Value switch
        {
            RunbookOutcome.Listed listed => Results.Ok(listed.Runbooks),
            RunbookOutcome.Read read => Results.Ok(read.Runbook),
            RunbookOutcome.NotesSaved saved => Results.Ok(saved.Notes),
            RunbookOutcome.TestAdded added => Results.Created((string?)null, added.Test),
            RunbookOutcome.TestSaved saved => Results.Ok(saved.Test),
            RunbookOutcome.History history => Results.Ok(history.Revisions),
            RunbookOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            RunbookOutcome.Full => ProblemResults.BadRequest(
                "The runbook is full",
                $"A runbook holds at most {RunbookRules.MaxLiveTests} tests that are not retired. Retire one first."),
            RunbookOutcome.Changed => ProblemResults.RunbookChanged(),
            RunbookOutcome.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<RunbookOutcome>.Denied => ProblemResults.Forbidden(MayNotUse),
        _ => Results.NotFound(),
    };
}
