using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>What one caller was answered by the eight finding operations of recording.</summary>
public sealed record RecSweepAnswers(
    HttpStatusCode List,
    HttpStatusCode Record,
    HttpStatusCode Read,
    HttpStatusCode Update,
    HttpStatusCode Assign,
    HttpStatusCode Note,
    HttpStatusCode File,
    HttpStatusCode Removal)
{
    public static RecSweepAnswers Every(HttpStatusCode status) =>
        new(status, status, status, status, status, status, status, status);
}

/// <summary>A finding with one file of its own, as somebody else addresses it.</summary>
public sealed record RecTarget(Guid Project, Guid Release, Guid Run, Guid Finding, Guid File, int RowVersion);

/// <summary>Drivers over several operations, so a test body stays linear.</summary>
public static class RecSweep
{
    public static async Task<RecSweepAnswers> AnswersAsync(
        RecFindingClient client, RecTarget target, Guid caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(target);
        var list = await client.ListRawAsync(target.Project, [], cancellationToken);
        var record = await client.CreateRawAsync(
            target.Release, RecBodies.Record(target.Run, RecBodies.Bug("A stranger's finding")), cancellationToken);
        var read = await client.GetRawAsync(target.Release, target.Finding, cancellationToken);
        var update = await client.UpdateRawAsync(
            target.Release, target.Finding, RecBodies.Update(RecBodies.Bug("Rewritten"), target.RowVersion), cancellationToken);
        var assign = await client.AssignRawAsync(
            target.Release, target.Finding, RecBodies.Assign(caller, target.RowVersion), cancellationToken);
        var note = await client.NoteRawAsync(target.Release, target.Finding, RecBodies.Note("seen too"), cancellationToken);
        var file = await client.FileRawAsync(target.Release, target.Finding, target.File, null, cancellationToken);
        var removal = await client.RemoveFileRawAsync(target.Release, target.Finding, target.File, cancellationToken);
        return new RecSweepAnswers(
            list.StatusCode,
            record.StatusCode,
            read.StatusCode,
            update.StatusCode,
            assign.StatusCode,
            note.StatusCode,
            file.StatusCode,
            removal.StatusCode);
    }

    /// <summary>The four writes of a report, in this order: record, update, note, remove a file.</summary>
    public static async Task<IReadOnlyList<RestResponse>> WritesAsync(
        RecFindingClient client, RecTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(target);
        return
        [
            await client.CreateRawAsync(
                target.Release, RecBodies.Record(target.Run, RecBodies.Bug("Not a tester's")), cancellationToken),
            await client.UpdateRawAsync(
                target.Release, target.Finding, RecBodies.Update(RecBodies.Bug("Rewritten"), target.RowVersion), cancellationToken),
            await client.NoteRawAsync(target.Release, target.Finding, RecBodies.Note("seen too"), cancellationToken),
            await client.RemoveFileRawAsync(target.Release, target.Finding, target.File, cancellationToken),
        ];
    }

    /// <summary>
    /// The three writes that are a person's, in this order: assign the question, turn the bug into a question, rule the question a bug.
    /// </summary>
    public static async Task<IReadOnlyList<RestResponse>> DecisionsAsync(
        RecFindingClient client, Guid releaseId, Finding bug, Finding question, Guid owner, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(bug);
        ArgumentNullException.ThrowIfNull(question);
        var ruling = RecBodies.Question()
            .With("kind", "BUG")
            .With("expected", "A refund of 0.00 EUR is refused.")
            .With("decidedBy", "Ruling by a token")
            .With("foundInKey", question.FoundInKey);
        var turned = RecBodies.Bug().With("kind", "QUESTION").With("foundInKey", bug.FoundInKey);
        return
        [
            await client.AssignRawAsync(
                releaseId, question.Id, RecBodies.Assign(owner, question.RowVersion), cancellationToken),
            await client.UpdateRawAsync(
                releaseId, bug.Id, RecBodies.Update(turned, bug.RowVersion), cancellationToken),
            await client.UpdateRawAsync(
                releaseId, question.Id, RecBodies.Update(ruling, question.RowVersion), cancellationToken),
        ];
    }

    /// <summary>Each answer's problem <c>type</c>.</summary>
    public static IReadOnlyList<string?> Types(IReadOnlyList<RestResponse> answers) =>
        answers.Select(answer => ApiClient.Deserialize<Problem>(answer).Type).ToList();

    /// <summary>Every answer's status and body, for a failure's message.</summary>
    public static string Served(IReadOnlyList<RestResponse> answers) =>
        string.Join(Environment.NewLine, answers.Select(answer => $"{(int)answer.StatusCode} {answer.Content}"));
}
