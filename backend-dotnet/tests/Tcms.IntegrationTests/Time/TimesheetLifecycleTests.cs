using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// A submitted period is editable by nobody, and a rejected one is editable again (plan 032 Q1): the port of the Java
/// <c>com.tcms.time.TimesheetLifecycleTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TimesheetLifecycleTests : BothBackendsTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);
    private static readonly TimesheetDecisionInput Approve = new(TimesheetDecisionInputDecision.APPROVE, null);
    private static readonly TimesheetDecisionInput WithdrawRejection = new(TimesheetDecisionInputDecision.WITHDRAW_REJECTION, null);

    private TimesheetClient dana = null!;
    private TimesheetClient paula = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var storefront = await Seed.TrackerProjectAsync(company, "LSF", "Storefront", Cancellation);
        var loyalty = await Seed.TrackerProjectAsync(company, "LLY", "Loyalty", Cancellation);
        var engineer = await Seed.TrackerMemberAsync(
            company, "Dana Engineer", RoleIds.TestEngineer, [storefront, loyalty], Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [storefront], Cancellation);
        await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("LSF-1", "Guest checkout") { EstimateHours = 16.00m }, Cancellation);
        await Seed.TimeIssueFactAsync(company, loyalty, new TimeIssueRow("LLY-1", "Points ledger"), Cancellation);
        dana = Api.Timesheets(await IssuedSessionAsync(engineer, company));
        paula = Api.Timesheets(await IssuedSessionAsync(manager, company));
    }

    [Test]
    public async Task Should_RefuseANewEntry_When_ThePeriodIsSubmitted()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var refused = await dana.LogRawAsync(TimeEntryBodies.Meeting(Day, 1.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "The fortnight this day falls in is SUBMITTED, so nothing in it can be changed. A rejected period is editable "
                + "again; an approved one is final."));
    }

    [Test]
    public async Task Should_RefuseANewEntry_When_ThePeriodIsApproved()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);
        await paula.DecideAsync(logged.PeriodId, Approve, Cancellation);

        var refused = await dana.LogRawAsync(TimeEntryBodies.Meeting(Day, 1.0), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "The fortnight this day falls in is APPROVED, so nothing in it can be changed. A rejected period is editable "
                + "again; an approved one is final."));
    }

    [Test]
    public async Task Should_UnlockThePeriodAndKeepTheNote_When_ItIsRejected()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var rejected = await paula.DecideAsync(
            logged.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.REJECT, "re-point LSF-1"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(rejected.State, Is.EqualTo(TimesheetState.REJECTED));
            Assert.That(rejected.Editable, Is.True);
            Assert.That(rejected.DecisionNote, Is.EqualTo("re-point LSF-1"));
            Assert.That(rejected.Entries.Select(entry => entry.Editable), Is.EqualTo(new[] { true }));
        });
        await dana.LogAsync(TimeEntryBodies.Meeting(Day, 1.0), Cancellation);
    }

    [Test]
    public async Task Should_LeaveThePeriodSubmitted_When_ARejectionCarriesNoNote()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var refused = await paula.DecideRawAsync(
            logged.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.REJECT, "   "), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        var period = await dana.GetAsync(logged.PeriodId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "note" }));
            Assert.That(period.State, Is.EqualTo(TimesheetState.SUBMITTED));
        });
    }

    [Test]
    public async Task Should_KeepTheNoteAsHistory_When_ARejectedPeriodIsSubmittedAgain()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);
        await paula.DecideAsync(
            logged.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.REJECT, "split the Tuesday"), Cancellation);

        var again = await dana.SubmitAsync(logged.PeriodId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(again.State, Is.EqualTo(TimesheetState.SUBMITTED));
            Assert.That(again.DecisionNote, Is.EqualTo("split the Tuesday"));
        });
    }

    [Test]
    public async Task Should_PutThePeriodBackToSubmitted_When_ARejectionIsWithdrawn()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);
        await paula.DecideAsync(
            logged.PeriodId, new TimesheetDecisionInput(TimesheetDecisionInputDecision.REJECT, "sent back by mistake"), Cancellation);

        var withdrawn = await paula.DecideAsync(logged.PeriodId, WithdrawRejection, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(withdrawn.State, Is.EqualTo(TimesheetState.SUBMITTED));
            Assert.That(withdrawn.Editable, Is.False);
            Assert.That(withdrawn.DecisionNote, Is.EqualTo("sent back by mistake"));
        });
    }

    [Test]
    public async Task Should_AnswerAConflict_When_AnOpenPeriodIsApproved()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await paula.DecideRawAsync(logged.PeriodId, Approve, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "This period is OPEN. Reload it to see where it stands — somebody may have acted on it since this screen was "
                + "opened."));
    }

    [Test]
    public async Task Should_RefuseTheSubmit_When_AManagerSubmitsSomebodyElsesPeriod()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);

        var refused = await paula.SubmitRawAsync(logged.PeriodId, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Is.EqualTo("You can only submit your own timesheet."));
    }

    [Test]
    public async Task Should_FileAnErrorUnderIssueKey_When_AnIssueEntryNamesNoIssue()
    {
        var entry = new TimeEntryInput(2.0, null, null, CalendarDay.Of(Day), TimeSubjectType.ISSUE);

        var refused = await dana.LogRawAsync(entry, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "issueKey" }));
    }

    [Test]
    public async Task Should_FileAnErrorUnderIssueKey_When_AMeetingNamesAnIssue()
    {
        var entry = new TimeEntryInput(2.0, "LSF-1", null, CalendarDay.Of(Day), TimeSubjectType.MEETING);

        var refused = await dana.LogRawAsync(entry, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "issueKey" }));
    }

    [TestCase(0.1)]
    [TestCase(25.0)]
    public async Task Should_RefuseTheHours_When_TheyAreOutsideAQuarterHourToADay(double hours)
    {
        var refused = await dana.LogRawAsync(TimeEntryBodies.Meeting(Day, hours), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "hours"),
            Is.EqualTo(new[]
            {
                "Between 0.25 and 24 hours. A quarter of an hour is the smallest unit this product records, and a day is the "
                + "largest.",
            }));
    }

    [Test]
    public async Task Should_QueueThePeriodWithTheApproversProjectAlone_When_ItSpansTwoProjects()
    {
        await dana.LogAsync(TimeEntryBodies.Issue("LSF-1", Day, 3.0), Cancellation);
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("LLY-1", Day, 2.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var queue = await paula.QueueAsync(Day, Cancellation);

        Assert.That(queue.Select(row => row.Period.Id), Is.EqualTo(new[] { logged.PeriodId }));
        Assert.Multiple(() =>
        {
            Assert.That(queue[0].Period.PersonName, Is.EqualTo("Dana Engineer"));
            Assert.That(queue[0].Period.LoggedHours, Is.EqualTo(5.0));
            Assert.That(
                queue[0].ProjectTotals.Select(total => (total.ProjectName, total.Hours)),
                Is.EqualTo(new[] { ("Storefront", 3.0) }));
        });
        var approved = await paula.DecideAsync(logged.PeriodId, Approve, Cancellation);
        Assert.That(approved.State, Is.EqualTo(TimesheetState.APPROVED));
    }

    [Test]
    public async Task Should_QueueThePeriod_When_ItNamesNoProjectAtAll()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var queue = await paula.QueueAsync(Day, Cancellation);

        Assert.That(queue.Select(row => row.Period.Id), Is.EqualTo(new[] { logged.PeriodId }));
    }

    [Test]
    public async Task Should_RefuseTheQueueAndTheDecision_When_TheCallerHoldsOnlyTimeLog()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 4.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var queue = await dana.QueueRawAsync(Day, Cancellation);
        var decision = await dana.DecideRawAsync(logged.PeriodId, Approve, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(queue.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), queue.Content);
            Assert.That(decision.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), decision.Content);
        });
    }
}
