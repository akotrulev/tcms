using System.Net;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// Who reaches a runbook at all (spec <c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, AC23's runbook half; scenario TP-013 of
/// <c>docs/test-plans/045-runbooks-and-runs.md</c>).
/// </summary>
public sealed class RunbookAccessTests : RunbookAcceptanceTest
{
    [Test, Category("AC23"), Category("TP-013")]
    public async Task Should_AnswerNotFoundAndChangeNothing_When_ACallerOfAnotherCompanyOrWithNoGrantAsks()
    {
        var notes = await MemberRunbooks.SetNotesAsync(
            World.Project, Payments, RunbookBodies.Notes("Use the sandbox shop."), Cancellation);
        var test = await MemberRunbooks.AddTestAsync(
            World.Project, Payments, RunbookBodies.Test("Late refund", "Day 31."), Cancellation);
        var before = await MemberRunbooks.GetRawAsync(World.Project, Payments, Cancellation);
        var auditedBefore = await RunbookAuditAsync();

        var outsider = await RunbookSweep.AnswersAsync(
            RunbooksAs(World.Outsider), World.Project, Payments, test, notes.RevisionId, Cancellation);
        var noGrant = await RunbookSweep.AnswersAsync(
            RunbooksAs(World.NoGrant), World.Project, Payments, test, notes.RevisionId, Cancellation);
        var after = await MemberRunbooks.GetRawAsync(World.Project, Payments, Cancellation);
        var history = await MemberRunbooks.RevisionsAsync(World.Project, Payments, test.Id, Cancellation);
        var auditedAfter = await RunbookAuditAsync();

        Assert.Multiple(() =>
        {
            Assert.That(outsider, Is.EqualTo(RunbookSweepAnswers.Every(HttpStatusCode.NotFound)), "another company");
            Assert.That(noGrant, Is.EqualTo(RunbookSweepAnswers.Every(HttpStatusCode.NotFound)), "no grant on the project");
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
            Assert.That(after.Content, Is.EqualTo(before.Content));
            Assert.That(history.Select(revision => revision.Body), Is.EqualTo(new[] { "Day 31." }));
            Assert.That(auditedAfter, Has.Count.EqualTo(auditedBefore.Count), "a refused call records no save");
        });
    }
}
