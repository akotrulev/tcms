using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// <c>GET /timesheets/periods</c> and the reading of another person's period, which no Java test drives (plan 032 B3): the Java
/// <c>TimesheetService#list</c> and <c>#find</c>, held against both backends.
/// </summary>
[TestFixture]
public sealed class TimesheetHistoryTests : ApiTest
{
    private TimesheetClient dana = null!;
    private TimesheetClient sam = null!;
    private TimesheetClient paula = null!;
    private TimesheetClient vera = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "HIS", "History Project", Cancellation);
        var engineer = await Seed.TrackerMemberAsync(company, "Dana Engineer", RoleIds.Member, [project], Cancellation);
        var colleague = await Seed.TrackerMemberAsync(company, "Sam Engineer", RoleIds.Member, [project], Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        var reader = await Seed.TrackerMemberAsync(company, "Vera Reader", RoleIds.AutomationService, [project], Cancellation); // 034: was Viewer. Automation Service: the only project grant left that sees the project and logs no time.
        vera = Api.Timesheets(await IssuedSessionAsync(reader, company));
        dana = Api.Timesheets(await IssuedSessionAsync(engineer, company));
        sam = Api.Timesheets(await IssuedSessionAsync(colleague, company));
        paula = Api.Timesheets(await IssuedSessionAsync(manager, company));
    }

    [Test]
    public async Task Should_ListTheCallersOwnPeriodsNewestFirst_When_SeveralExist()
    {
        await LogFortnightsAsync(dana, 3);
        await LogFortnightsAsync(sam, 1);

        var periods = await dana.ListAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                periods.Select(period => CalendarDay.On(period.StartsOn)),
                Is.EqualTo(new[] { new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 16), new DateOnly(2026, 1, 1) }));
            Assert.That(periods.Select(period => period.PersonName).Distinct(), Is.EqualTo(new[] { "Dana Engineer" }));
            Assert.That(periods.Select(period => period.LoggedHours), Is.EqualTo(new[] { 1.0, 1.0, 1.0 }));
        });
    }

    [TestCase(null, 6)]
    [TestCase(2, 2)]
    [TestCase(0, 1)]
    [TestCase(100, 7)]
    public async Task Should_BoundTheList_When_ALimitIsAskedOrNot(int? limit, int expected)
    {
        await LogFortnightsAsync(dana, 7);

        var periods = await dana.ListAsync(limit, Cancellation);

        Assert.That(periods, Has.Count.EqualTo(expected));
    }

    [Test]
    public async Task Should_ReadSomebodyElsesPeriod_When_TheCallerHoldsTimeReadAndRefuseItOtherwise()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(new DateOnly(2026, 1, 5), 1.0), Cancellation);

        var allowed = await paula.GetRawAsync(logged.PeriodId, Cancellation);
        var refused = await sam.GetRawAsync(logged.PeriodId, Cancellation);
        var missing = await dana.GetRawAsync(Guid.Empty, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), allowed.Content);
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), missing.Content);
        });
    }

    [Test]
    public async Task Should_RefuseTheCallersOwnSheet_When_TheyHoldTimeLogNowhere()
    {
        var current = await vera.CurrentRawAsync(new DateOnly(2026, 9, 7), Cancellation);
        var history = await vera.ListRawAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(current.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), current.Content);
            Assert.That(history.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), history.Content);
        });
    }

    private async Task LogFortnightsAsync(TimesheetClient client, int count)
    {
        DateOnly[] days =
        [
            new(2026, 1, 1), new(2026, 1, 16), new(2026, 2, 1), new(2026, 2, 16), new(2026, 3, 1), new(2026, 3, 16),
            new(2026, 4, 1),
        ];
        foreach (var day in days.Take(count))
        {
            await client.LogAsync(TimeEntryBodies.Meeting(day, 1.0), Cancellation);
        }
    }
}
