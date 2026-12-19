using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// Approving posts hours onto the issue and rolls them up to the epic, and pending is never summed into approved (plan 032 Q1):
/// the port of the Java <c>com.tcms.time.TimeRollupTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TimeRollupTests : BothBackendsTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);
    private static readonly TimesheetDecisionInput Approve = new(TimesheetDecisionInputDecision.APPROVE, null);

    private TimesheetClient dana = null!;
    private TimesheetClient paula = null!;
    private TimeRollupClient rollups = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "RUP", "Rollup Project", Cancellation);
        var other = await Seed.TrackerProjectAsync(company, "OTH", "Somebody Else's Project", Cancellation);
        var engineer = await Seed.TrackerMemberAsync(company, "Dana Engineer", RoleIds.TestEngineer, [project], Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        var epic = await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("RUP-100", "Checkout") { TypeLevel = "EPIC" }, Cancellation);
        await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("RUP-118", "Guest checkout") { EpicId = epic, EstimateHours = 16.00m }, Cancellation);
        await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("RUP-119", "Saved cards") { EpicId = epic, EstimateHours = 8.00m }, Cancellation);
        await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("RUP-120", "Address validation") { EpicId = epic }, Cancellation);
        await Seed.TimeIssueFactAsync(company, other, new TimeIssueRow("OTH-1", "Not Dana's") { EstimateHours = 4.00m }, Cancellation);
        var danaToken = await IssuedSessionAsync(engineer, company);
        dana = Api.Timesheets(danaToken);
        rollups = Api.TimeRollups(danaToken);
        paula = Api.Timesheets(await IssuedSessionAsync(manager, company));
    }

    [Test]
    public async Task Should_CountTheHoursAsPending_When_ThePeriodIsNotApproved()
    {
        await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", Day, 14.0), Cancellation);

        var rollup = await rollups.IssueAsync("RUP-118", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(rollup.ApprovedHours, Is.Zero);
            Assert.That(rollup.PendingHours, Is.EqualTo(14.0));
            Assert.That(rollup.EstimateHours, Is.EqualTo(16.0));
        });
    }

    [Test]
    public async Task Should_PostTheHoursToTheIssueAndTheEpic_When_ThePeriodIsApproved()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", Day, 14.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        await paula.DecideAsync(logged.PeriodId, Approve, Cancellation);

        var issue = await rollups.IssueAsync("RUP-118", Cancellation);
        var epic = await rollups.EpicAsync("RUP-100", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issue.ApprovedHours, Is.EqualTo(14.0));
            Assert.That(issue.PendingHours, Is.Zero);
            Assert.That(issue.EstimateHours, Is.EqualTo(16.0));
            Assert.That(epic.ApprovedHours, Is.EqualTo(14.0));
            Assert.That(epic.PendingHours, Is.Zero);
            Assert.That(epic.EstimateHours, Is.EqualTo(24.0));
            Assert.That(epic.Children.Select(child => child.IssueKey), Is.EqualTo(new[] { "RUP-118", "RUP-119", "RUP-120" }));
        });
    }

    [Test]
    public async Task Should_CarryPendingAndApprovedApart_When_ASecondFortnightIsStillOpen()
    {
        var first = await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", Day, 6.0), Cancellation);
        await dana.SubmitAsync(first.PeriodId, Cancellation);
        await paula.DecideAsync(first.PeriodId, Approve, Cancellation);

        await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", new DateOnly(2026, 9, 20), 4.0), Cancellation);

        var issue = await rollups.IssueAsync("RUP-118", Cancellation);
        var epic = await rollups.EpicAsync("RUP-100", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issue.ApprovedHours, Is.EqualTo(6.0));
            Assert.That(issue.PendingHours, Is.EqualTo(4.0));
            Assert.That(epic.ApprovedHours, Is.EqualTo(6.0));
            Assert.That(epic.PendingHours, Is.EqualTo(4.0));
            Assert.That(epic.Children.Select(child => child.ApprovedHours), Is.EqualTo(new[] { 6.0, 0.0, 0.0 }));
        });
    }

    [Test]
    public async Task Should_AnswerZeroHoursAndKeepTheEstimate_When_TheLastEntryIsDeleted()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", Day, 3.0), Cancellation);

        var deleted = await dana.DeleteEntryRawAsync(logged.Id, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        var rollup = await rollups.IssueAsync("RUP-118", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(rollup.PendingHours, Is.Zero);
            Assert.That(rollup.ApprovedHours, Is.Zero);
            Assert.That(rollup.EstimateHours, Is.EqualTo(16.0));
        });
    }

    [Test]
    public async Task Should_FlagOnlyTheEstimatedChild_When_ChildrenRunOverTheirHours()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("RUP-119", Day, 9.0), Cancellation);
        await dana.LogAsync(TimeEntryBodies.Issue("RUP-120", Day, 5.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);
        await paula.DecideAsync(logged.PeriodId, Approve, Cancellation);

        var epic = await rollups.EpicAsync("RUP-100", Cancellation);

        Assert.That(
            epic.Children.Select(child => (child.IssueKey, child.EstimateHours, child.ApprovedHours, child.OverEstimate)),
            Is.EqualTo(new (string, double?, double, bool)[]
            {
                ("RUP-118", 16.0, 0.0, false),
                ("RUP-119", 8.0, 9.0, true),
                ("RUP-120", null, 5.0, false),
            }));
    }

    [Test]
    public async Task Should_AnswerTheRowsInTheOrderAsked_When_SeveralKeysAreRead()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Issue("RUP-118", Day, 14.0), Cancellation);
        await dana.LogAsync(TimeEntryBodies.Issue("RUP-119", Day, 3.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);
        await paula.DecideAsync(logged.PeriodId, Approve, Cancellation);

        var rows = await rollups.IssuesAsync(["RUP-119", "RUP-118"], Cancellation);

        Assert.That(
            rows.Select(row => (row.IssueKey, row.EstimateHours, row.ApprovedHours, row.PendingHours)),
            Is.EqualTo(new (string, double?, double, double)[] { ("RUP-119", 8.0, 3.0, 0.0), ("RUP-118", 16.0, 14.0, 0.0) }));
    }

    [Test]
    public async Task Should_AnswerAZeroRowAndNoRowForTheUnknownKey_When_NothingWasLogged()
    {
        var rows = await rollups.IssuesAsync(["RUP-118", "RUP-404"], Cancellation);

        Assert.That(
            rows.Select(row => (row.IssueKey, row.EstimateHours, row.ApprovedHours, row.PendingHours)),
            Is.EqualTo(new (string, double?, double, double)[] { ("RUP-118", 16.0, 0.0, 0.0) }));
    }

    [Test]
    public async Task Should_DropTheUnreadableKey_When_ItIsAskedBesideAReadableOne()
    {
        var rows = await rollups.IssuesAsync(["RUP-118", "OTH-1"], Cancellation);

        Assert.That(rows.Select(row => row.IssueKey), Is.EqualTo(new[] { "RUP-118" }));
    }

    [Test]
    public async Task Should_AnswerAnEmptyList_When_NoKeyAskedIsReadable()
    {
        var rows = await rollups.IssuesAsync(["OTH-1"], Cancellation);

        Assert.That(rows, Is.Empty);
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheEpicPathNamesAStory()
    {
        var response = await rollups.EpicRawAsync("RUP-118", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheIssueKeyIsUnknown()
    {
        var response = await rollups.IssueRawAsync("RUP-999", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }
}
