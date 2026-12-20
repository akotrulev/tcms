using Tcms.Http.Contract;
using EntryRow = Tcms.Billing.Persistence.RateCardEntry;

namespace Tcms.Billing.UnitTests;

/// <summary>
/// The rate ladder (019 D-d), the one rule in this module that decides money: the port of the Java
/// <c>com.tcms.billing.PricingTest</c>, its literals the spec.
/// </summary>
[TestFixture]
public sealed class PricingTests
{
    private static readonly Guid Card = new("50000000-0000-4000-8000-000000000001");
    private static readonly Guid Company = new("50001000-0000-4000-8000-000000000001");
    private static readonly Guid Project = new("50002000-0000-4000-8000-000000000001");
    private static readonly Guid OtherProject = new("50002000-0000-4000-8000-000000000002");
    private static readonly Guid Mira = new("50003000-0000-4000-8000-000000000001");
    private static readonly Guid Tomas = new("50003000-0000-4000-8000-000000000002");
    private static readonly Guid TestLead = new("50004000-0000-4000-8000-000000000001");
    private static readonly Guid TestEngineer = new("50004000-0000-4000-8000-000000000002");

    private static readonly DateOnly January = new(2026, 1, 1);
    private static readonly DateOnly July = new(2026, 7, 1);
    private static readonly DateOnly AJuneDay = new(2026, 6, 15);
    private static readonly DateOnly AJulyDay = new(2026, 7, 15);

    private static readonly EntryRow[] ThreeRungs =
    [
        Entry(1, RateCardScope.ALL_ROLES, null, null, 95.00m, January),
        Entry(2, RateCardScope.ROLE, null, TestLead, 120.00m, January),
        Entry(3, RateCardScope.PERSON, Mira, null, 140.00m, July),
    ];

    [Test]
    public void Should_PriceAtThePersonsEntry_When_ItIsEffectiveOnTheDay() =>
        Assert.That(Rate(ThreeRungs, Staffed(Mira, Project, TestLead), Mira, AJulyDay), Is.EqualTo(140.00m));

    [Test]
    public void Should_FallToTheRole_When_ThePersonsEntryStartsLater() =>
        Assert.That(Rate(ThreeRungs, Staffed(Mira, Project, TestLead), Mira, AJuneDay), Is.EqualTo(120.00m));

    [Test]
    public void Should_FallToAllRoles_When_ThePersonHoldsNoRole() =>
        Assert.That(Rate(ThreeRungs, Staffed(Tomas, Project), Tomas, AJulyDay), Is.EqualTo(95.00m));

    [Test]
    public void Should_IgnoreARole_When_ItIsHeldOnAnotherProject() =>
        Assert.That(Rate(ThreeRungs[..2], Staffed(Mira, OtherProject, TestLead), Mira, AJulyDay), Is.EqualTo(95.00m));

    [Test]
    public void Should_TakeTheHigherRate_When_TwoRolesMatch()
    {
        EntryRow[] card =
        [
            Entry(1, RateCardScope.ROLE, null, TestEngineer, 95.00m, January),
            Entry(2, RateCardScope.ROLE, null, TestLead, 120.00m, January),
        ];

        Assert.That(Rate(card, Staffed(Mira, Project, TestLead, TestEngineer), Mira, AJulyDay), Is.EqualTo(120.00m));
    }

    [TestCase(6, 150.00)]
    [TestCase(7, 110.00)]
    public void Should_ResolveEachRolesDateFirst_When_ARateWasRenegotiatedDown(int month, double expected)
    {
        EntryRow[] card =
        [
            Entry(1, RateCardScope.ROLE, null, TestLead, 150.00m, January),
            Entry(2, RateCardScope.ROLE, null, TestLead, 90.00m, July),
            Entry(3, RateCardScope.ROLE, null, TestEngineer, 110.00m, January),
        ];

        var rate = Rate(card, Staffed(Mira, Project, TestLead, TestEngineer), Mira, new DateOnly(2026, month, 15));

        Assert.That(rate, Is.EqualTo(Tcms.Http.TcmsDecimal.FromDouble(expected)));
    }

    [Test]
    public void Should_TakeTheHigherRate_When_TwoEntriesOfOneScopeShareADate()
    {
        EntryRow[] card =
        [
            Entry(1, RateCardScope.ALL_ROLES, null, null, 90.00m, January),
            Entry(2, RateCardScope.ALL_ROLES, null, null, 95.00m, January),
        ];

        Assert.That(Rate(card, Staffed(Mira, Project), Mira, AJulyDay), Is.EqualTo(95.00m));
    }

    [Test]
    public void Should_PriceNothing_When_NoEntryIsEffectiveYet()
    {
        EntryRow[] card = [Entry(1, RateCardScope.ALL_ROLES, null, null, 95.00m, July)];

        Assert.That(PricingService.RateFor(card, Staffed(Mira, Project), Mira, Project, AJuneDay), Is.Null);
    }

    [Test]
    public void Should_PriceNothing_When_TheCardHasNoEntries() =>
        Assert.That(PricingService.RateFor([], Staffed(Mira, Project), Mira, Project, AJulyDay), Is.Null);

    [Test]
    public void Should_UseTheProjectGrantAlone_When_ItReplacesAnInheritedRole()
    {
        var demoted = new HeldRoles(
            new Dictionary<(Guid, Guid), IReadOnlySet<Guid>> { [(Mira, Project)] = new HashSet<Guid> { TestEngineer } },
            new Dictionary<Guid, IReadOnlySet<Guid>> { [Mira] = new HashSet<Guid> { TestLead } });
        EntryRow[] card =
        [
            Entry(1, RateCardScope.ROLE, null, TestLead, 120.00m, January),
            Entry(2, RateCardScope.ROLE, null, TestEngineer, 95.00m, January),
        ];

        Assert.That(Rate(card, demoted, Mira, AJulyDay), Is.EqualTo(95.00m));
    }

    [Test]
    public void Should_UseTheCompanyWideRole_When_NoGrantNamesTheProject()
    {
        var inherited = new HeldRoles(
            new Dictionary<(Guid, Guid), IReadOnlySet<Guid>>(),
            new Dictionary<Guid, IReadOnlySet<Guid>> { [Mira] = new HashSet<Guid> { TestLead } });

        Assert.That(Rate(ThreeRungs[..2], inherited, Mira, AJulyDay), Is.EqualTo(120.00m));
    }

    [Test]
    public void Should_SayWhichRungMatched_When_APersonsEntryPrices()
    {
        EntryRow[] card = [Entry(1, RateCardScope.PERSON, Mira, null, 140.00m, January)];

        var priced = PricingService.RateFor(card, Staffed(Mira, Project), Mira, Project, AJulyDay);

        Assert.That(priced, Is.EqualTo(new Priced(140.00m, RateCardScope.PERSON, Mira, null)));
    }

    private static decimal? Rate(IReadOnlyCollection<EntryRow> card, HeldRoles held, Guid person, DateOnly spentOn) =>
        PricingService.RateFor(card, held, person, Project, spentOn)?.Rate;

    private static HeldRoles Staffed(Guid person, Guid project, params Guid[] roles) => new(
        new Dictionary<(Guid, Guid), IReadOnlySet<Guid>> { [(person, project)] = roles.ToHashSet() },
        new Dictionary<Guid, IReadOnlySet<Guid>>());

    private static EntryRow Entry(int number, RateCardScope scope, Guid? person, Guid? role, decimal rate, DateOnly from) =>
        EntryRow.Create(
            new Guid($"50005000-0000-4000-8000-{number:D12}"),
            Company,
            Card,
            scope.ToString(),
            person,
            role,
            rate,
            from,
            DateTimeOffset.UnixEpoch);
}
