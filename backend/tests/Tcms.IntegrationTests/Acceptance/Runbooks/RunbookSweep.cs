using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>What each of the six runbook operations answered one caller.</summary>
public sealed record RunbookSweepAnswers(
    HttpStatusCode List,
    HttpStatusCode Read,
    HttpStatusCode SaveNotes,
    HttpStatusCode AddTest,
    HttpStatusCode UpdateTest,
    HttpStatusCode Revisions)
{
    public static RunbookSweepAnswers Every(HttpStatusCode status) => new(status, status, status, status, status, status);
}

/// <summary>Calls all six operations on one area's runbook. Each write is one that would land if the caller were let through.</summary>
public static class RunbookSweep
{
    public static async Task<RunbookSweepAnswers> AnswersAsync(
        RunbookClient runbooks,
        Guid projectId,
        Guid areaId,
        RunbookTest test,
        Guid notesRevision,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runbooks);
        ArgumentNullException.ThrowIfNull(test);
        var list = await runbooks.ListRawAsync(projectId, cancellationToken);
        var read = await runbooks.GetRawAsync(projectId, areaId, cancellationToken);
        var saveNotes = await runbooks.SetNotesRawAsync(
            projectId, areaId, RunbookBodies.Notes("Intruder notes", notesRevision), cancellationToken);
        var addTest = await runbooks.AddTestRawAsync(
            projectId, areaId, RunbookBodies.Test("Intruder test", "Send the data out."), cancellationToken);
        var updateTest = await runbooks.UpdateTestRawAsync(
            test.Id, RunbookBodies.Test("Intruder title", "Intruder text").With("replaces", test.RevisionId), cancellationToken);
        var revisions = await runbooks.RevisionsRawAsync(projectId, areaId, test.Id, cancellationToken);
        return new RunbookSweepAnswers(
            list.StatusCode, read.StatusCode, saveNotes.StatusCode, addTest.StatusCode, updateTest.StatusCode, revisions.StatusCode);
    }
}
