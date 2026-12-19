using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;
using Tcms.Staffing;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoStaffingSeederTests
{
    private IProfileService profiles = null!;
    private IAbsenceService absences = null!;
    private IAllocationService allocations = null!;
    private DemoSeedReport report = null!;
    private DemoStaffingSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        profiles = Substitute.For<IProfileService>();
        absences = Substitute.For<IAbsenceService>();
        allocations = Substitute.For<IAllocationService>();
        report = new DemoSeedReport();
        seeder = new DemoStaffingSeeder(profiles, absences, allocations, Fixed.MidDecember);

        Skills("Test strategy", "Playwright", "Java", "TypeScript", "Accessibility");
        profiles.PutProfileAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new StaffingOutcome<PersonProfile>.Written(Views.Of<PersonProfile>(new { })));
        allocations.CreateAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new StaffingOutcome<Allocation>.Written(Views.Of<Allocation>(new { })));
        Absences();
        absences.CreateAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new StaffingOutcome<Absence>.Written(Views.Of<Absence>(new { })));
    }

    [Test]
    public async Task Should_AllocateThreeMonthsAndBookAHalfDay_When_Staffing()
    {
        await SeedAsync();

        await allocations.Received(1).CreateAsync(
            Ids.Of("admin"),
            Fixed.Project,
            new AllocationBody(Ids.Of("lead"), 60, new DateOnly(2026, 12, 1), new DateOnly(2027, 2, 28), null),
            Arg.Any<CancellationToken>());
        await absences.Received(1).CreateAsync(
            Ids.Of("admin"),
            Ids.Of("engineer"),
            new AbsenceBody(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10), "LEAVE", 0.5, "Half day — dentist"),
            Arg.Any<CancellationToken>());
        await profiles.ReceivedWithAnyArgs(3).PutSkillsAsync(default, default, default!, default);
        Assert.That(report.Render(), Does.Contain("5 skills").And.Not.Contain("Notes"));
    }

    [Test]
    public async Task Should_BookNoSecondAbsence_When_TheDayAlreadyHasOne()
    {
        Absences(Views.Of<Absence>(new { }));

        await SeedAsync();

        await absences.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_StaySilent_When_AnAllocationAlreadyStands()
    {
        allocations.CreateAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new StaffingOutcome<Allocation>.Conflict("overlaps", "already there"));

        await SeedAsync();

        Assert.That(report.Render(), Does.Not.Contain("allocation was refused"));
    }

    [Test]
    public async Task Should_NoteEveryRefusal_When_TheServicesRefuse()
    {
        profiles.PutProfileAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new StaffingOutcome<PersonProfile>.Forbidden());
        allocations.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(
            new StaffingOutcome<Allocation>.Invalid("percent", "too high"), new StaffingOutcome<Allocation>.Forbidden());
        absences.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new StaffingOutcome<Absence>.Missing());

        await SeedAsync();

        Assert.That(
            report.Render(),
            Does.Contain("a staffing profile was refused")
                .And.Contain("an allocation was refused: percent: too high")
                .And.Contain($"an allocation was refused on project {Fixed.Project}")
                .And.Contain("the demo absence was refused"));
    }

    [Test]
    public async Task Should_NoteWhoHasNoKnownSkill_When_TheVocabularyIsPartial()
    {
        Skills("TypeScript");

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain($"no known skills to assign to {Ids.Of("lead")}"));
        await profiles.ReceivedWithAnyArgs(1).PutSkillsAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_SeedNoProfile_When_TheVocabularyIsUnreadable()
    {
        profiles.ListSkillsAsync(default, default)
            .ReturnsForAnyArgs(new StaffingOutcome<IReadOnlyList<Skill>>.Forbidden());

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("unreadable").And.Contain("no staffing profiles were seeded"));
        await profiles.DidNotReceiveWithAnyArgs().PutProfileAsync(default, default, default!, default);
    }

    private void Skills(params string[] names) =>
        profiles.ListSkillsAsync(default, default).ReturnsForAnyArgs(new StaffingOutcome<IReadOnlyList<Skill>>.Written(
            [.. names.Select(name => Views.Of<Skill>(new { id = Ids.Of(name), name }))]));

    private void Absences(params Absence[] found) =>
        absences.ListAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new StaffingOutcome<IReadOnlyList<Absence>>.Written(found));

    private Task SeedAsync() => seeder.SeedAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);
}
