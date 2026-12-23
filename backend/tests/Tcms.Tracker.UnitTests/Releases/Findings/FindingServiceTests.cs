using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Persistence;
using Tcms.Tracker.Releases.Findings;

namespace Tcms.Tracker.UnitTests.Releases.Findings;

/// <summary>
/// Plan 046: what the finding operations answer, how a finding's row changes, and the list's own decisions. The writes
/// themselves need the real store and are proved by the acceptance tests.
/// </summary>
[TestFixture]
public sealed class FindingServiceTests
{
    private static readonly Guid Recorder = new("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Manager = new("01900000-0000-7000-8000-0000000000a2");
    private static readonly Guid Found = new("01900000-0000-7000-8000-0000000000b1");
    private static readonly Guid Ran = new("01900000-0000-7000-8000-0000000000b2");
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyDictionary<Guid, string> Live =
        new Dictionary<Guid, string> { [Found] = "Checkout", [Ran] = "Payments" };

    private static ReleaseFinding Recorded() => ReleaseFinding.Record(
        Found, Found, Found, Found, Found, 3, Recorder, byToken: true, idempotencyKey: "k", Now);

    private static FindingContent Report(Priority? severity, string? environment = "stage") =>
        new(
            "A title", FindingKind.BUG, severity, "1.", null, null, null, environment, null, null, null, null, null, false,
            null, null, []);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IResult Answered(object answer) =>
        FindingEndpoints.Answer(new TrackerGate<FindingAnswer>.Allowed((FindingAnswer)answer));

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Refusal(new FindingAnswer.NotCut(), 422, "release-not-cut");
        yield return Refusal(new FindingAnswer.Frozen("why."), 422, "release-frozen");
        yield return Refusal(new FindingAnswer.AssistantNotAllowed(), 403, "assistant-not-allowed");
        yield return Refusal(new FindingAnswer.PersonRequired(), 403, "person-required");
        yield return Refusal(new FindingAnswer.NotAReleaseIssue(), 422, "not-a-release-issue");
        yield return Refusal(new FindingAnswer.NotARunResult(), 422, "not-a-run-result");
        yield return Refusal(new FindingAnswer.NotYourDraft(), 409, "not-your-draft");
        yield return Refusal(new FindingAnswer.Changed(), 409, "finding-changed");
        yield return Refusal(new FindingAnswer.NotOpen(), 422, "finding-not-open");
        yield return Refusal(new FindingAnswer.Logged(), 422, "finding-logged");
        yield return Refusal(new FindingAnswer.Question(), 422, "finding-question");
        yield return Refusal(new FindingAnswer.Incomplete("account."), 422, "finding-incomplete");
        yield return Refusal(new FindingAnswer.NotReturnable(), 422, "not-returnable");
        yield return Refusal(new FindingAnswer.IssueNotOpen(), 422, "issue-not-open");
        yield return Refusal(new FindingAnswer.NotADuplicateTarget(), 422, "not-a-duplicate-target");
        yield return Refusal(new FindingAnswer.CheckChanged(), 409, "check-changed");
    }

    private static TestCaseData Refusal(object answer, int status, string type) =>
        new TestCaseData(answer, status, type).SetArgDisplayNames(answer.GetType().Name);

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheRefusalsProblem_When_TheWriteIsRefused(object answer, int status, string type)
    {
        var problem = ((ProblemResult)Answered(answer)).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(status));
            Assert.That(problem.Type, Is.EqualTo(type));
        });
    }

    [Test]
    public void Should_Answer403_When_ATokenWritesOnAnothersRun() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.NotYourRun())), Is.EqualTo(403));

    [Test]
    public void Should_Answer403_When_TheFileIsSomebodyElses() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.NotYourFile())), Is.EqualTo(403));

    [Test]
    public void Should_Answer400_When_AMemberIsAtFault() =>
        Assert.That(
            StatusOf(Answered(new FindingAnswer.Invalid(FieldErrors.One("title", "Say what goes wrong.")))),
            Is.EqualTo(400));

    [Test]
    public void Should_Answer404_When_NothingIsThere() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.NotFound())), Is.EqualTo(404));

    [Test]
    public void Should_Answer204_When_AFileIsRemoved() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.FileRemoved())), Is.EqualTo(204));

    [Test]
    public void Should_Answer200WithThePage_When_FindingsAreListed() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.Listed(new FindingSummaryPage([], 0, 50, 0)))), Is.EqualTo(200));

    [Test]
    public void Should_Answer403_When_TheCallerLacksThePermission() =>
        Assert.That(StatusOf(FindingEndpoints.Answer(new TrackerGate<FindingAnswer>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheProjectIsUnreachable() =>
        Assert.That(StatusOf(FindingEndpoints.Answer(new TrackerGate<FindingAnswer>.Unreachable())), Is.EqualTo(404));

    [Test]
    public void Should_Answer409_When_TheFoundInIssueMovedMeanwhile() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.IssueStale())), Is.EqualTo(409));

    [Test]
    public void Should_Answer403_When_TheCallerMayNotWriteIssues() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.MayNotWriteIssues())), Is.EqualTo(403));

    [Test]
    public void Should_Answer200_When_SimilarIsRead() =>
        Assert.That(StatusOf(Answered(new FindingAnswer.Similar(new SimilarToFinding([], [])))), Is.EqualTo(200));

    [Test]
    public void Should_HoldWhatItBecameAndWhoVerifiedIt_When_ItIsLogged()
    {
        var finding = Recorded();

        finding.Log(FindingOutcome.EXISTING, Found, Manager, Now);

        Assert.That(
            (finding.Status, finding.Outcome, finding.IssueId, finding.VerifiedBy, finding.VerifiedAt, finding.RowVersion),
            Is.EqualTo(("LOGGED", "EXISTING", (Guid?)Found, (Guid?)Manager, (DateTime?)Now.UtcDateTime, 2)));
    }

    [Test]
    public void Should_HoldWhyAndWhoClosedIt_When_ItIsClosed()
    {
        var finding = Recorded();

        finding.Close(FindingCloseReason.DUPLICATE, "Same.", Found, Manager, Now);

        Assert.That(
            (finding.Status, finding.CloseReason, finding.CloseNote, finding.DuplicateOfId, finding.ClosedBy, finding.RowVersion),
            Is.EqualTo(("CLOSED", "DUPLICATE", "Same.", (Guid?)Found, (Guid?)Manager, 2)));
    }

    [Test]
    public void Should_HoldNothingOfTheLog_When_ALoggedOneIsReopened()
    {
        var finding = Recorded();
        finding.Log(FindingOutcome.EXISTING, Found, Manager, Now);

        finding.Reopen(Now);

        Assert.That(
            (finding.Status, finding.Outcome, finding.IssueId, finding.VerifiedBy, finding.VerifiedAt, finding.RowVersion),
            Is.EqualTo(("OPEN", (string?)null, (Guid?)null, (Guid?)null, (DateTime?)null, 3)));
    }

    [Test]
    public void Should_HoldNothingOfTheClose_When_AClosedOneIsReopened()
    {
        var finding = Recorded();
        finding.Close(FindingCloseReason.DUPLICATE, "Same.", Found, Manager, Now);

        finding.Reopen(Now);

        Assert.That(
            (finding.CloseReason, finding.CloseNote, finding.DuplicateOfId, finding.ClosedBy, finding.ClosedAt),
            Is.EqualTo(((string?)null, (string?)null, (Guid?)null, (Guid?)null, (DateTime?)null)));
    }

    [Test]
    public void Should_BeOpenAndTheRecorders_When_ItIsRecorded()
    {
        var finding = Recorded();

        Assert.That(
            (finding.Status, finding.OwnerId, finding.CreatedBy, finding.ByToken, finding.RowVersion),
            Is.EqualTo(("OPEN", (Guid?)Recorder, Recorder, true, 1)));
    }

    [Test]
    public void Should_BeMedium_When_ARecordingNamesNoSeverity()
    {
        var finding = Recorded();

        finding.Write(Report(severity: null), null, null);

        Assert.That(finding.Severity, Is.EqualTo("MEDIUM"));
    }

    [Test]
    public void Should_KeepTheSeverityAndClearTheRest_When_AReplacementLeavesThemOut()
    {
        var finding = Recorded();
        finding.Write(Report(Priority.HIGH), Found, Ran);

        finding.Write(Report(severity: null, environment: null), null, null);

        Assert.That(
            (finding.Severity, finding.Environment, finding.FoundInIssueId, finding.SameAsIssueId),
            Is.EqualTo(("HIGH", (string?)null, (Guid?)null, (Guid?)null)));
    }

    [Test]
    public void Should_RaiseTheVersion_When_ItChanges()
    {
        var finding = Recorded();

        finding.Changed(Now.AddMinutes(1));

        Assert.That((finding.RowVersion, finding.UpdatedAt), Is.EqualTo((2, Now.AddMinutes(1).UtcDateTime)));
    }

    [Test]
    public void Should_SayWhoRuled_When_APersonRules()
    {
        var finding = Recorded();

        finding.Rule(Manager, Now);

        Assert.That((finding.RuledBy, finding.RuledAt), Is.EqualTo(((Guid?)Manager, (DateTime?)Now.UtcDateTime)));
    }

    [Test]
    public void Should_HoldNoRuling_When_ItIsAQuestionAgain()
    {
        var finding = Recorded();
        finding.Rule(Manager, Now);

        finding.Unrule();

        Assert.That((finding.RuledBy, finding.RuledAt), Is.EqualTo(((Guid?)null, (DateTime?)null)));
    }

    [Test]
    public void Should_HaveNoOwner_When_NobodyIsAssigned()
    {
        var finding = Recorded();

        finding.Assign(null);

        Assert.That(finding.OwnerId, Is.Null);
    }

    [TestCase(null, null, 0, 50)]
    [TestCase(-1, 0, 0, 50)]
    [TestCase(2, 25, 2, 25)]
    [TestCase(0, 500, 0, 200)]
    public void Should_BoundThePage_When_ItIsAskedFor(int? page, int? size, int shownPage, int shownSize) =>
        Assert.That(FindingReader.PageOf(page, size), Is.EqualTo((shownPage, shownSize)));

    [Test]
    public void Should_PutItInTheIssuesArea_When_TheIssueHasALiveOne() =>
        Assert.That(FindingReader.AreaOf(Found, Ran, Live), Is.EqualTo(Found));

    [Test]
    public void Should_PutItInTheRunsArea_When_TheIssueHasNone() =>
        Assert.That(FindingReader.AreaOf(null, Ran, Live), Is.EqualTo(Ran));

    [Test]
    public void Should_PutItInNoArea_When_NeitherAreaIsStillInTheList() =>
        Assert.That(FindingReader.AreaOf(Recorder, Manager, Live), Is.Null);

    [Test]
    public void Should_ReadAFilterByItsName_When_ItIsOneOfThem() =>
        Assert.That(
            FindingReader.Named<FindingStatus>(new FieldErrors(), "status", "LOGGED"), Is.EqualTo(FindingStatus.LOGGED));

    [TestCase("logged")]
    [TestCase("1")]
    public void Should_RefuseTheFilter_When_ItIsNotAName(string sent)
    {
        var errors = new FieldErrors();

        FindingReader.Named<FindingStatus>(errors, "status", sent);

        Assert.That(errors.ToDictionary().Keys, Is.EqualTo(new[] { "status" }));
    }
}
