using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;
using Tcms.Time;
using TimeEntry = Tcms.Http.Contract.TimeEntry;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoTimeSeederTests
{
    private ITimeEntryService entries = null!;
    private ITimesheetService timesheets = null!;
    private DemoSeedReport report = null!;
    private DemoTimeSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        entries = Substitute.For<ITimeEntryService>();
        timesheets = Substitute.For<ITimesheetService>();
        report = new DemoSeedReport();
        seeder = new DemoTimeSeeder(entries, timesheets, Fixed.MidDecember);

        timesheets.CurrentAsync(default, default, default).ReturnsForAnyArgs(Period(0));
        timesheets.SubmitAsync(default, default, default).ReturnsForAnyArgs(Period(1));
        timesheets.DecideAsync(default, default, default!, default).ReturnsForAnyArgs(Period(1));
    }

    [TestCase(0, 3, 3)]
    [TestCase(1, 3, 2)]
    [TestCase(2, 1, 1)]
    public async Task Should_LogSubmitAndApprove_When_TheClientIsBilled(int slot, int logged, int approved)
    {
        await SeedAsync(slot, "WEB-1");

        await entries.ReceivedWithAnyArgs(logged).LogAsync(default, default!, default);
        await timesheets.ReceivedWithAnyArgs(logged).SubmitAsync(default, default, default);
        await timesheets.ReceivedWithAnyArgs(approved).DecideAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_LogAgainstLastMonth_When_TheFirstClientIsBilled()
    {
        await SeedAsync(0, "WEB-1");

        await entries.Received(1).LogAsync(
            Ids.Of("lead"),
            new TimeEntryBody("ISSUE", "WEB-1", new DateOnly(2026, 11, 10), 12, "Demo data"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_NoteAndLogNothing_When_ThereIsNoIssue()
    {
        await SeedAsync(0, null);

        Assert.That(report.Render(), Does.Contain("no issue to log an hour against"));
        await entries.DidNotReceiveWithAnyArgs().LogAsync(default, default!, default);
    }

    [Test]
    public async Task Should_LogNothing_When_TheFortnightAlreadyHasHours()
    {
        timesheets.CurrentAsync(default, default, default).ReturnsForAnyArgs(Period(8));

        await SeedAsync(0, "WEB-1");

        await entries.DidNotReceiveWithAnyArgs().LogAsync(default, default!, default);
        Assert.That(report.Render(), Does.Not.Contain("Notes"));
    }

    [Test]
    public async Task Should_Note_When_ThePeriodIsUnreadable()
    {
        timesheets.CurrentAsync(default, default, default).ReturnsForAnyArgs(new TimeOutcome<TimesheetPeriod>.Forbidden());

        await SeedAsync(2, "WEB-1");

        Assert.That(report.Render(), Does.Contain("a demo timesheet period was unreadable"));
    }

    [Test]
    public async Task Should_SubmitNothing_When_ThePeriodCannotBeReadBack()
    {
        timesheets.CurrentAsync(default, default, default)
            .ReturnsForAnyArgs(Period(0), new TimeOutcome<TimesheetPeriod>.Forbidden());

        await SeedAsync(2, "WEB-1");

        await timesheets.DidNotReceiveWithAnyArgs().SubmitAsync(default, default, default);
    }

    [Test]
    public async Task Should_NoteAndNotApprove_When_TheSubmissionIsRefused()
    {
        timesheets.SubmitAsync(default, default, default).ReturnsForAnyArgs(new TimeOutcome<TimesheetPeriod>.Forbidden());

        await SeedAsync(2, "WEB-1");

        Assert.That(report.Render(), Does.Contain("could not be submitted"));
        await timesheets.DidNotReceiveWithAnyArgs().DecideAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_Note_When_TheApprovalIsRefused()
    {
        timesheets.DecideAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new TimeOutcome<TimesheetPeriod>.Forbidden());

        await SeedAsync(2, "WEB-1");

        Assert.That(report.Render(), Does.Contain("could not be approved"));
    }

    private static TimeOutcome<TimesheetPeriod> Period(double hours) =>
        new TimeOutcome<TimesheetPeriod>.Written(
            Views.Of<TimesheetPeriod>(new { id = Ids.Of("period"), loggedHours = hours }));

    private Task SeedAsync(int slot, string? subject) =>
        seeder.HoursAsync(Fixed.Cast, subject, slot, report, CancellationToken.None);
}
