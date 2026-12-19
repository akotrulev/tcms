using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// Over-allocation is a daily peak, not a monthly sum (plan 032 Q1): the port of the Java
/// <c>com.tcms.staffing.OverAllocationTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class OverAllocationTests : BothBackendsTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);

    private StaffingClient staffing = null!;
    private AllocationClient projectStaffing = null!;
    private Guid company;
    private Guid loyalty;
    private Guid portal;
    private Guid developer;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        loyalty = await Seed.TrackerProjectAsync(company, "PKLOY", "Acme Loyalty", Cancellation);
        portal = await Seed.TrackerProjectAsync(company, "PKPOR", "Bergstrom Portal", Cancellation);
        var accountManager = await Seed.TrackerMemberAsync(company, "M. Manager", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, accountManager, Cancellation);
        developer = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
        var projectManager = await Seed.TrackerMemberAsync(company, "P. Manager", RoleIds.ProjectManager, [loyalty], Cancellation);
        await Seed.PersonProfileAsync(company, developer, 40m, Cancellation);
        staffing = Api.Staffing(await IssuedSessionAsync(accountManager, company));
        projectStaffing = Api.Allocations(await IssuedSessionAsync(projectManager, company));
    }

    [Test]
    public async Task Should_RaiseTheFlagAtAHundredAndOne_When_AllocationsOverlap()
    {
        await Seed.AllocationAsync(company, loyalty, developer, 50, Mon, Fri, Cancellation);
        await Seed.AllocationAsync(company, portal, developer, 51, Mon, Fri, Cancellation);

        var view = await staffing.PersonAsync(developer, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.PeakPercent, Is.EqualTo(101));
            Assert.That(view.OverAllocated, Is.True);
            Assert.That(CalendarDay.On(view.PeakOn), Is.EqualTo(Mon));
            Assert.That(view.AllocatedPercent, Is.EqualTo(101));
            Assert.That(view.FreePercent, Is.Zero);
            Assert.That(view.Allocations.Select(span => span.ProjectKey), Is.EquivalentTo(new[] { "PKLOY", "PKPOR" }));
        });
    }

    [Test]
    public async Task Should_NotRaiseTheFlag_When_TwoWholeAllocationsFollowEachOther()
    {
        await Seed.AllocationAsync(company, loyalty, developer, 100, Mon, Mon.AddDays(1), Cancellation);
        await Seed.AllocationAsync(company, portal, developer, 100, Mon.AddDays(2), Fri, Cancellation);

        var view = await staffing.PersonAsync(developer, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.PeakPercent, Is.EqualTo(100));
            Assert.That(view.OverAllocated, Is.False);
        });
    }

    [Test]
    public async Task Should_CarryTheTotalAndNameNoOtherProject_When_AProjectManagerReadsTheProjectsStaffing()
    {
        await Seed.AllocationAsync(company, loyalty, developer, 50, Mon, Fri, Cancellation);
        await Seed.AllocationAsync(company, portal, developer, 51, Mon, Fri, Cancellation);

        var view = await projectStaffing.StaffingAsync(loyalty, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                view.People.Select(person => (person.PercentOnThisProject, person.TotalPercent, person.OverAllocated)),
                Is.EqualTo(new[] { (50, 101, true) }));
            Assert.That(view.Allocations.Select(row => row.ProjectId), Is.EqualTo(new[] { loyalty }));
        });
    }

    [Test]
    public async Task Should_RaiseTheFlagWithNoHours_When_TheOverAllocatedPersonHasNoProfile()
    {
        await Seed.RemovePersonProfileAsync(company, developer, Cancellation);
        await Seed.AllocationAsync(company, loyalty, developer, 60, Mon, Fri, Cancellation);
        await Seed.AllocationAsync(company, portal, developer, 60, Mon, Fri, Cancellation);

        var view = await staffing.PersonAsync(developer, Mon, Fri, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Profile, Is.Null);
            Assert.That(view.CapacityHours, Is.Null);
            Assert.That(view.UtilisationPercent, Is.Null);
            Assert.That(view.PeakPercent, Is.EqualTo(120));
            Assert.That(view.OverAllocated, Is.True);
        });
    }
}
