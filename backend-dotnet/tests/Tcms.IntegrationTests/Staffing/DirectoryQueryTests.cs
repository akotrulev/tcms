using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// Who is free next month with skill X (plan 032 Q1): the port of the Java <c>com.tcms.staffing.DirectoryQueryTest</c>. Ada holds
/// both skills and is booked solid, Bo holds both and is free, Cai holds one.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class DirectoryQueryTests : BothBackendsTest
{
    private static readonly DateOnly First = new(2026, 10, 1);
    private static readonly DateOnly Last = new(2026, 10, 30);

    private StaffingClient staffing = null!;
    private Guid manager;
    private Guid ada;
    private Guid bo;
    private Guid cai;
    private Guid playwright;
    private Guid java;

    [SetUp]
    public async Task SeedTheDirectoryAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "DIRP", "Directory Project", Cancellation);
        manager = await Seed.TrackerMemberAsync(company, "M. Manager", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, manager, Cancellation);
        ada = await Seed.TrackerMemberAsync(company, "Ada Booked", Cancellation);
        bo = await Seed.TrackerMemberAsync(company, "Bo Free", Cancellation);
        cai = await Seed.TrackerMemberAsync(company, "Cai Onlyjava", Cancellation);
        await Seed.PersonProfileAsync(company, ada, 40m, Cancellation);
        await Seed.AllocationAsync(company, project, ada, 100, First, Last, Cancellation);
        staffing = Api.Staffing(await IssuedSessionAsync(manager, company));
        playwright = (await staffing.CreateSkillAsync(new SkillInput("Playwright"), Cancellation)).Id;
        java = (await staffing.CreateSkillAsync(new SkillInput("Java"), Cancellation)).Id;
        await staffing.PutSkillsAsync(ada, new PersonSkillsInput([playwright, java]), Cancellation);
        await staffing.PutSkillsAsync(bo, new PersonSkillsInput([playwright, java]), Cancellation);
        await staffing.PutSkillsAsync(cai, new PersonSkillsInput([java]), Cancellation);
    }

    [Test]
    public async Task Should_AnswerThePersonWithBothSkillsAndAFreeDay_When_BothFiltersAreSent()
    {
        var matches = await staffing.PeopleAsync(First, Last, [playwright, java], First, Cancellation);

        Assert.That(matches.Select(match => match.Person.Id), Is.EqualTo(new[] { bo }));
        Assert.Multiple(() =>
        {
            Assert.That(CalendarDay.On(matches[0].FreeFrom), Is.EqualTo(First));
            Assert.That(matches[0].Skills.Select(skill => skill.Name), Is.EqualTo(new[] { "Java", "Playwright" }));
        });
    }

    [Test]
    public async Task Should_KeepTheBookedPerson_When_OnlyTheSkillsAreSent()
    {
        var matches = await staffing.PeopleAsync(First, Last, [playwright, java], null, Cancellation);

        Assert.That(matches.Select(match => match.Person.Id), Is.EquivalentTo(new[] { ada, bo }));
    }

    [Test]
    public async Task Should_ListEveryMember_When_NoFilterIsSent()
    {
        var everybody = await staffing.PeopleAsync(First, Last, [], null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(everybody.Select(person => person.Person.Id), Is.EquivalentTo(new[] { manager, ada, bo, cai }));
            Assert.That(everybody.Where(person => person.Profile is null).Select(person => person.Person.Id),
                Is.EquivalentTo(new[] { manager, bo, cai }));
        });
    }

    [Test]
    public async Task Should_MatchNobody_When_NobodyHoldsTheSkill()
    {
        var cobol = await staffing.CreateSkillAsync(new SkillInput("COBOL"), Cancellation);

        var matches = await staffing.PeopleAsync(First, Last, [cobol.Id], null, Cancellation);

        Assert.That(matches, Is.Empty);
    }

    [Test]
    public async Task Should_AnswerAConflict_When_ASkillNameIsRepeatedInAnotherCase()
    {
        var refused = await staffing.CreateSkillRawAsync(new SkillInput("playwright"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "This company's vocabulary already has \"playwright\". Names are matched case-insensitively, so \"Playwright\" and "
                + "\"playwright\" are one skill — a directory whose filter missed half the people who have the skill would be worse "
                + "than no filter."));
    }
}
