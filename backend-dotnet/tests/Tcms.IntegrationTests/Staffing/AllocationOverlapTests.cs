using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// An allocation may not overlap itself, and the server refuses rather than merging (plan 032 Q1): the port of the Java
/// <c>com.tcms.staffing.AllocationOverlapTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class AllocationOverlapTests : BothBackendsTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Tue = new(2026, 9, 8);
    private static readonly DateOnly Thu = new(2026, 9, 10);
    private static readonly DateOnly Fri = new(2026, 9, 11);

    private AllocationClient allocations = null!;
    private Guid loyalty;
    private Guid portal;
    private Guid developer;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        loyalty = await Seed.TrackerProjectAsync(company, "OVLOY", "Acme Loyalty", Cancellation);
        portal = await Seed.TrackerProjectAsync(company, "OVPOR", "Bergstrom Portal", Cancellation);
        var manager = await Seed.TrackerMemberAsync(
            company, "P. Manager", RoleIds.ProjectManager, [loyalty, portal], Cancellation);
        developer = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
        allocations = Api.Allocations(await IssuedSessionAsync(manager, company));
    }

    [Test]
    public async Task Should_RefuseNamingTheRangeItHit_When_ASecondAllocationOverlaps()
    {
        await allocations.CreateAsync(loyalty, new AllocationInput(CalendarDay.Of(Fri), null, 50, developer, CalendarDay.Of(Mon)), Cancellation);

        var refused = await allocations.CreateRawAsync(
            loyalty, new AllocationInput(CalendarDay.Of(Fri.AddDays(3)), null, 30, developer, CalendarDay.Of(Thu)), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "This person is already on this project from 2026-09-07 to 2026-09-11. One person has one bar per project, so "
                + "change that allocation instead of adding a second one — merging them silently would change a number somebody "
                + "typed."));
    }

    [Test]
    public async Task Should_AllowBothAllocations_When_TheSameDaysAreOnDifferentProjects()
    {
        var first = await allocations.CreateAsync(
            loyalty, new AllocationInput(CalendarDay.Of(Fri), null, 50, developer, CalendarDay.Of(Mon)), Cancellation);

        var second = await allocations.CreateAsync(
            portal, new AllocationInput(CalendarDay.Of(Fri), null, 40, developer, CalendarDay.Of(Mon)), Cancellation);

        Assert.That(new[] { first.ProjectId, second.ProjectId }, Is.EqualTo(new[] { loyalty, portal }));
    }

    [Test]
    public async Task Should_AmendThePercentAlone_When_APatchCoversItsOwnDays()
    {
        var created = await allocations.CreateAsync(
            loyalty, new AllocationInput(CalendarDay.Of(Fri), null, 50, developer, CalendarDay.Of(Mon)), Cancellation);

        var amended = await allocations.PatchAsync(loyalty, created.Id, new CaseBody().With("percent", 80), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(amended.Percent, Is.EqualTo(80));
            Assert.That(CalendarDay.On(amended.StartsOn), Is.EqualTo(Mon));
            Assert.That(CalendarDay.On(amended.EndsOn), Is.EqualTo(Fri));
        });
    }

    [Test]
    public async Task Should_RefuseThePatch_When_ItMovesARangeOntoAnotherAllocation()
    {
        var first = await allocations.CreateAsync(
            loyalty, new AllocationInput(CalendarDay.Of(Tue), null, 50, developer, CalendarDay.Of(Mon)), Cancellation);
        await allocations.CreateAsync(
            loyalty, new AllocationInput(CalendarDay.Of(Fri), null, 30, developer, CalendarDay.Of(Thu)), Cancellation);

        var refused = await allocations.PatchRawAsync(
            loyalty, first.Id, new CaseBody().With("endsOn", CalendarDay.Iso(Fri)), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("from 2026-09-10 to 2026-09-11"));
    }

    [Test]
    public async Task Should_AnswerNotFound_When_AnAllocationIsAddressedThroughAnotherProject()
    {
        var onPortal = await allocations.CreateAsync(
            portal, new AllocationInput(CalendarDay.Of(Fri), null, 50, developer, CalendarDay.Of(Mon)), Cancellation);

        var response = await allocations.DeleteRawAsync(loyalty, onPortal.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }
}
