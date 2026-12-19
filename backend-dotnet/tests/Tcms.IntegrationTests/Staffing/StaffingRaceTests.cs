using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.IntegrationTests.Harness;
using Tcms.Staffing;
using Tcms.Staffing.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AbsenceView = Tcms.Http.Contract.Absence;
using AllocationView = Tcms.Http.Contract.Allocation;
using ProfileView = Tcms.Http.Contract.PersonProfile;
using SkillView = Tcms.Http.Contract.Skill;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// Writers that race (plan 032 D16 and D18): a lost <c>lock_version</c> is a 409, one person gets one bar however many ask at once,
/// and two first writes of one row do not break its unique key. The stale cases use no threads: a scope reads the row, another
/// connection bumps it, and the service then writes over what it read.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class StaffingRaceTests : DotnetOnlyTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);
    private const int Writers = 8;

    private Guid company;
    private Guid project;
    private Guid admin;
    private Guid developer;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "RACE", "Raced Project", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", RoleIds.ProjectManager, [project], Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        developer = await Seed.TrackerMemberAsync(company, "D. Developer", Cancellation);
    }

    [Test]
    public async Task Should_AnswerStale_When_AnAllocationIsAmendedOverANewerVersion()
    {
        var created = await AllocateAsync();
        using var body = JsonDocument.Parse("""{"percent":10}""");

        var outcome = await OverAStaleRowAsync<Allocation, StaffingOutcome<AllocationView>>(
            "allocation",
            row => row.Id == Written(created).Id,
            provider => provider.GetRequiredService<AllocationService>().AmendAsync(
                admin,
                project,
                Written(created).Id,
                new AllocationPatchBody(10, null, null, null),
                new PatchBody(body.RootElement),
                Cancellation));

        Assert.That(outcome, Is.EqualTo(new StaffingOutcome<AllocationView>.Stale("allocation")));
    }

    [Test]
    public async Task Should_AnswerStale_When_AnAllocationIsDeletedOverANewerVersion()
    {
        var id = Written(await AllocateAsync()).Id;

        var outcome = await OverAStaleRowAsync<Allocation, StaffingOutcome<Guid>>(
            "allocation",
            row => row.Id == id,
            provider => provider.GetRequiredService<AllocationService>().DeleteAsync(admin, project, id, Cancellation));

        Assert.That(outcome, Is.EqualTo(new StaffingOutcome<Guid>.Stale("allocation")));
    }

    [Test]
    public async Task Should_AnswerStale_When_AProfileIsReplacedOverANewerVersion()
    {
        await PutProfileAsync();

        var outcome = await OverAStaleRowAsync<PersonProfile, StaffingOutcome<ProfileView>>(
            "person_profile",
            row => row.UserId == developer,
            provider => provider.GetRequiredService<ProfileService>()
                .PutProfileAsync(admin, developer, new PersonProfileBody(20, null, null, null), Cancellation));

        Assert.That(outcome, Is.EqualTo(new StaffingOutcome<ProfileView>.Stale("profile")));
    }

    [Test]
    public async Task Should_AnswerStale_When_AnAbsenceIsRemovedOverANewerVersion()
    {
        var recorded = await InScopeAsync(provider => provider.GetRequiredService<AbsenceService>()
            .CreateAsync(admin, developer, new AbsenceBody(Mon, Mon, "LEAVE", null, null), Cancellation));
        var id = ((StaffingOutcome<AbsenceView>.Written)recorded).Value.Id;

        var outcome = await OverAStaleRowAsync<Absence, StaffingOutcome<Guid>>(
            "absence",
            row => row.Id == id,
            provider => provider.GetRequiredService<AbsenceService>().DeleteAsync(admin, developer, id, Cancellation));

        Assert.That(outcome, Is.EqualTo(new StaffingOutcome<Guid>.Stale("absence")));
    }

    [Test]
    public async Task Should_DrawOneBar_When_ManyAllocateTheSameDaysAtOnce()
    {
        var outcomes = await AtOnceAsync(AllocateAsync);

        var rows = await InScopeAsync(provider => provider.GetRequiredService<TcmsDbContext>().Set<Allocation>()
            .CountAsync(row => row.ProjectId == project, Cancellation));
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(1));
            Assert.That(outcomes.OfType<StaffingOutcome<AllocationView>.Conflict>().Count(), Is.EqualTo(Writers - 1));
        });
    }

    [Test]
    public async Task Should_AcceptEveryOne_When_AFirstProfileIsPutManyTimesAtOnce()
    {
        var outcomes = await AtOnceAsync(PutProfileAsync);

        Assert.That(outcomes.OfType<StaffingOutcome<ProfileView>.Written>().Count(), Is.EqualTo(Writers));
    }

    [Test]
    public async Task Should_AnswerConflictToTheRest_When_OneSkillNameIsAddedManyTimesAtOnce()
    {
        var outcomes = await AtOnceAsync(() => InScopeAsync(provider =>
            provider.GetRequiredService<ProfileService>().CreateSkillAsync(admin, new SkillBody("Playwright"), Cancellation)));

        Assert.Multiple(() =>
        {
            Assert.That(outcomes.OfType<StaffingOutcome<SkillView>.Written>().Count(), Is.EqualTo(1));
            Assert.That(outcomes.OfType<StaffingOutcome<SkillView>.Conflict>().Count(), Is.EqualTo(Writers - 1));
        });
    }

    private Task<StaffingOutcome<AllocationView>> AllocateAsync() =>
        InScopeAsync(provider => provider.GetRequiredService<AllocationService>()
            .CreateAsync(admin, project, new AllocationBody(developer, 50, Mon, Fri, null), Cancellation));

    private Task<StaffingOutcome<ProfileView>> PutProfileAsync() =>
        InScopeAsync(provider => provider.GetRequiredService<ProfileService>()
            .PutProfileAsync(admin, developer, new PersonProfileBody(40, null, null, null), Cancellation));

    private static AllocationView Written(StaffingOutcome<AllocationView> outcome) =>
        ((StaffingOutcome<AllocationView>.Written)outcome).Value;

    private async Task<IReadOnlyList<T>> AtOnceAsync<T>(Func<Task<T>> write) =>
        await Task.WhenAll(Enumerable.Range(0, Writers).Select(_ => Task.Run(write, Cancellation)));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await work(scope.ServiceProvider);
    }

    /// <summary>
    /// Runs <paramref name="write"/> in a scope that has already read the row, after another connection moved its version on, so
    /// the service writes over the version it holds.
    /// </summary>
    private Task<TOutcome> OverAStaleRowAsync<TRow, TOutcome>(
        string table, Expression<Func<TRow, bool>> the, Func<IServiceProvider, Task<TOutcome>> write)
        where TRow : class =>
        InScopeAsync(async provider =>
        {
            await provider.GetRequiredService<TcmsDbContext>().Set<TRow>().SingleAsync(the, Cancellation);
            await using (var other = await SqlSession.SuperuserAsync(Connections, Cancellation))
            {
                await other.ExecuteAsync(
                    $"UPDATE {table} SET lock_version = lock_version + 1 WHERE company_id = @company",
                    Cancellation,
                    ("company", company));
            }

            return await write(provider);
        });
}
