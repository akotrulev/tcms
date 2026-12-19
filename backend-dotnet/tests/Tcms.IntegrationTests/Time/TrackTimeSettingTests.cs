using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// The "Track time on this project" switch on the wire (plan 032 Q1): the port of the Java
/// <c>com.tcms.time.TrackTimeSettingTest</c>. The settings endpoints are <c>project</c>'s and already ported, so each case also
/// reads what <c>time</c> does with the switch.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TrackTimeSettingTests : BothBackendsTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);

    private ProjectClient projects = null!;
    private TimesheetClient timesheets = null!;
    private Guid project;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "TTM", "Track Time Project", Cancellation);
        var paula = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("TTM-1", "Guest checkout"), Cancellation);
        var token = await IssuedSessionAsync(paula, company);
        projects = Api.Projects(token);
        timesheets = Api.Timesheets(token);
    }

    [Test]
    public async Task Should_TrackTime_When_NobodyHasConfiguredTheProject()
    {
        var settings = await projects.SettingsAsync(project, Cancellation);

        Assert.That(settings.TrackTime, Is.True);
        await timesheets.LogAsync(TimeEntryBodies.Issue("TTM-1", Day, 2.0), Cancellation);
    }

    [Test]
    public async Task Should_RefuseAnEntryOnTheProject_When_TrackingIsSwitchedOff()
    {
        var saved = await projects.SaveSettingsRawAsync(project, TrackTimeBodies.Full(trackTime: false), Cancellation);

        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), saved.Content);
        var settings = await projects.SettingsAsync(project, Cancellation);
        Assert.That(settings.TrackTime, Is.False);
        var refused = await timesheets.LogRawAsync(TimeEntryBodies.Issue("TTM-1", Day, 2.0), Cancellation);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "issueKey"),
            Is.EqualTo(new[]
            {
                "Time tracking is off on Track Time Project. Turn it on in the project's settings before logging hours against its "
                + "issues — nothing already recorded was deleted when it was turned off.",
            }));
    }

    [Test]
    public async Task Should_AcceptAnEntryAgain_When_TrackingIsSwitchedBackOn()
    {
        await projects.SaveSettingsRawAsync(project, TrackTimeBodies.Full(trackTime: false), Cancellation);

        var saved = await projects.SaveSettingsRawAsync(project, TrackTimeBodies.Full(trackTime: true), Cancellation);

        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), saved.Content);
        var settings = await projects.SettingsAsync(project, Cancellation);
        Assert.That(settings.TrackTime, Is.True);
        await timesheets.LogAsync(TimeEntryBodies.Issue("TTM-1", Day, 2.0), Cancellation);
    }

    [Test]
    public async Task Should_LeaveTrackingOn_When_TheSavedDocumentOmitsTrackTime()
    {
        var saved = await projects.SaveSettingsRawAsync(project, TrackTimeBodies.WithoutTrackTime(), Cancellation);

        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), saved.Content);
        var settings = await projects.SettingsAsync(project, Cancellation);
        Assert.That(settings.TrackTime, Is.True);
        await timesheets.LogAsync(TimeEntryBodies.Issue("TTM-1", Day, 2.0), Cancellation);
    }

    [Test]
    public async Task Should_KeepTheRecordedHours_When_TrackingIsSwitchedOffAndOnAgain()
    {
        await timesheets.LogAsync(TimeEntryBodies.Issue("TTM-1", Day, 2.0), Cancellation);

        await projects.SaveSettingsRawAsync(project, TrackTimeBodies.Full(trackTime: false), Cancellation);
        await projects.SaveSettingsRawAsync(project, TrackTimeBodies.Full(trackTime: true), Cancellation);

        var period = await timesheets.CurrentAsync(Day, Cancellation);
        Assert.That(period.Entries.Select(entry => entry.Hours), Is.EqualTo(new[] { 2.0 }));
    }
}
