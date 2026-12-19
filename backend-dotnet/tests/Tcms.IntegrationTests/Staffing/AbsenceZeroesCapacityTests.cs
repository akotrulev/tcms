using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// One absence, three surfaces, one number (plan 032 Q1): the port of the Java
/// <c>com.tcms.staffing.AbsenceZeroesCapacityTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class AbsenceZeroesCapacityTests : BothBackendsTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);

    private StaffingClient manager = null!;
    private StaffingClient developer = null!;
    private Guid company;
    private Guid project;
    private Guid managerId;
    private Guid developerId;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "ABSP", "Absence Project", Cancellation);
        managerId = await Seed.TrackerMemberAsync(company, "M. Manager", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, managerId, Cancellation);
        developerId = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
        await Seed.PersonProfileAsync(company, developerId, 40m, Cancellation);
        manager = Api.Staffing(await IssuedSessionAsync(managerId, company));
        developer = Api.Staffing(await IssuedSessionAsync(developerId, company));
    }

    [Test]
    public async Task Should_TakeEightHoursOffAllThreeFigures_When_AWholeDayOffIsRecorded()
    {
        var before = await manager.CapacityAsync(Mon, Fri, Cancellation);

        await manager.CreateAbsenceAsync(
            developerId, new AbsenceInput(null, CalendarDay.Of(Mon), AbsenceKind.LEAVE, null, CalendarDay.Of(Mon)), Cancellation);

        var after = await manager.CapacityAsync(Mon, Fri, Cancellation);
        var person = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);
        var self = await developer.MyCapacityAsync(Mon, Fri, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.People.Single(row => row.Person.Id == developerId).CapacityHours, Is.EqualTo(40.00));
            Assert.That(after.People.Single(row => row.Person.Id == developerId).CapacityHours, Is.EqualTo(32.00));
            Assert.That(person.CapacityHours, Is.EqualTo(32.00));
            Assert.That(self.CapacityHours, Is.EqualTo(32.00));
        });
    }

    [Test]
    public async Task Should_TakeHalfTheDayOff_When_TheAbsenceIsHalfADay()
    {
        await manager.CreateAbsenceAsync(
            developerId, new AbsenceInput(0.5, CalendarDay.Of(Mon), AbsenceKind.HOLIDAY, null, CalendarDay.Of(Mon)), Cancellation);

        var view = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.CapacityHours, Is.EqualTo(36.0));
            Assert.That(view.AbsenceHours, Is.EqualTo(4.0));
            Assert.That(
                view.Absences.Select(absence => (absence.Kind, absence.DayFraction)),
                Is.EqualTo(new[] { (AbsenceKind.HOLIDAY, 0.5) }));
        });
    }

    [Test]
    public async Task Should_AllocateAShareOfWhatIsLeft_When_AnAllocatedPersonIsAway()
    {
        await Seed.AllocationAsync(company, project, developerId, 50, Mon, Fri, Cancellation);
        await manager.CreateAbsenceAsync(
            developerId, new AbsenceInput(null, CalendarDay.Of(Mon), AbsenceKind.SICK, null, CalendarDay.Of(Mon)), Cancellation);

        var view = await manager.PersonAsync(developerId, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.AllocatedCapacityHours, Is.EqualTo(16.0));
            Assert.That(view.UtilisationPercent, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Should_RecordTheAbsence_When_APersonWithNoStaffingKeyRecordsTheirOwn()
    {
        await developer.CreateAbsenceAsync(
            developerId, new AbsenceInput(null, CalendarDay.Of(Mon), AbsenceKind.LEAVE, "Moving house", CalendarDay.Of(Mon)), Cancellation);

        var self = await developer.MyCapacityAsync(Mon, Fri, Cancellation);

        Assert.That(self.CapacityHours, Is.EqualTo(32.00));
    }

    [Test]
    public async Task Should_RefuseTheAbsence_When_APersonWithNoStaffingKeyRecordsSomebodyElses()
    {
        var refused = await developer.CreateAbsenceRawAsync(
            managerId, new AbsenceInput(null, CalendarDay.Of(Mon), AbsenceKind.LEAVE, null, CalendarDay.Of(Mon)), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo("You do not have permission to record absence on somebody else's behalf."));
    }
}
