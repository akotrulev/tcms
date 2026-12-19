using Tcms.Http.Contract;
using TeamEntity = Tcms.Identity.Persistence.Team;

namespace Tcms.Identity.UnitTests;

/// <summary>A team write's validation: names unique per company case-insensitively, parents of this company and never below.</summary>
[TestFixture]
public sealed class TeamEditTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Company = new("0000b600-0000-0000-0000-0000000000c1");
    private static readonly Guid EngineeringId = new("0000b600-0000-0000-0000-0000000000e1");
    private static readonly Guid PlatformId = new("0000b600-0000-0000-0000-0000000000e2");
    private static readonly Guid PaymentsId = new("0000b600-0000-0000-0000-0000000000e3");

    private static readonly TeamEntity Engineering = TeamEntity.Create(EngineeringId, Company, "Engineering", null, null, Now);
    private static readonly TeamEntity Platform = TeamEntity.Create(PlatformId, Company, "Platform", null, EngineeringId, Now);
    private static readonly TeamEntity Payments = TeamEntity.Create(PaymentsId, Company, "Payments", null, PlatformId, Now);
    private static readonly IReadOnlyList<TeamEntity> Chart = [Engineering, Platform, Payments];

    [Test]
    public void Should_TrimAndKeepTheFields_When_ACreateIsValid()
    {
        var outcome = TeamEdit.ValidateCreate(new TeamInput("  Owns QA  ", "  QA  ", EngineeringId), Chart);

        Assert.That(outcome, Is.EqualTo(new TeamEdit.Outcome.Valid(new TeamEdit("QA", "Owns QA", EngineeringId))));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_AskForAName_When_TheNameIsBlank(string? name)
    {
        Assert.That(Errors(TeamEdit.ValidateCreate(new TeamInput(null, name!, null), Chart))["name"], Is.EqualTo(new[] { "Enter a name for the team." }));
    }

    [Test]
    public void Should_RefuseTheLength_When_TheNameIsLongerThanTwoHundred()
    {
        Assert.That(
            Errors(TeamEdit.ValidateCreate(new TeamInput(null, new string('n', 201), null), Chart))["name"],
            Is.EqualTo(new[] { "Keep the name to 200 characters or fewer." }));
    }

    [Test]
    public void Should_AcceptTheName_When_ItIsExactlyTwoHundred()
    {
        Assert.That(TeamEdit.ValidateCreate(new TeamInput(null, new string('n', 200), null), Chart), Is.TypeOf<TeamEdit.Outcome.Valid>());
    }

    [Test]
    public void Should_NameTheStoredSpelling_When_TheNameDiffersOnlyInCase()
    {
        Assert.That(
            Errors(TeamEdit.ValidateCreate(new TeamInput(null, "PLATFORM", null), Chart))["name"],
            Is.EqualTo(new[] { "This company already has a team called \"Platform\"." }));
    }

    [Test]
    public void Should_AcceptItsOwnName_When_ATeamIsEdited()
    {
        Assert.That(TeamEdit.ValidateEdit(new TeamInput(null, "platform", EngineeringId), Platform, Chart), Is.TypeOf<TeamEdit.Outcome.Valid>());
    }

    [Test]
    public void Should_StoreNoDescription_When_TheDescriptionIsBlank()
    {
        var outcome = (TeamEdit.Outcome.Valid)TeamEdit.ValidateCreate(new TeamInput("   ", "QA", null), Chart);

        Assert.That(outcome.Edit.Description, Is.Null);
    }

    [Test]
    public void Should_RefuseTheLength_When_TheDescriptionIsLongerThanTwoThousand()
    {
        Assert.That(
            Errors(TeamEdit.ValidateCreate(new TeamInput(new string('d', 2001), "QA", null), Chart))["description"],
            Is.EqualTo(new[] { "Keep the description to 2000 characters or fewer." }));
    }

    [Test]
    public void Should_RefuseTheParent_When_ItIsNotInThisCompany()
    {
        Assert.That(
            Errors(TeamEdit.ValidateCreate(new TeamInput(null, "QA", Guid.Parse("0000b600-0000-0000-0000-0000000000ff")), Chart))["parentTeamId"],
            Is.EqualTo(new[] { "That parent team is not in this company." }));
    }

    [Test]
    public void Should_RefuseTheParent_When_ATeamIsItsOwnParent()
    {
        Assert.That(
            Errors(TeamEdit.ValidateEdit(new TeamInput(null, "Platform", PlatformId), Platform, Chart))["parentTeamId"],
            Is.EqualTo(new[] { "A team cannot be its own parent." }));
    }

    [Test]
    public void Should_RefuseTheCycle_When_ATeamMovesUnderItsGrandchild()
    {
        Assert.That(
            Errors(TeamEdit.ValidateEdit(new TeamInput(null, "Engineering", PaymentsId), Engineering, Chart))["parentTeamId"],
            Is.EqualTo(new[] { "\"Payments\" is below this team in the org chart, so moving it there would leave the branch pointing at itself." }));
    }

    [Test]
    public void Should_AllowTheMove_When_TheNewParentIsASibling()
    {
        var outcome = TeamEdit.ValidateEdit(new TeamInput(null, "Payments", EngineeringId), Payments, Chart);

        Assert.That(((TeamEdit.Outcome.Valid)outcome).Edit.ParentTeamId, Is.EqualTo(EngineeringId));
    }

    [Test]
    public void Should_StopWalking_When_TheStoredChartAlreadyHoldsACycle()
    {
        var loopA = TeamEntity.Create(Guid.Parse("0000b600-0000-0000-0000-0000000000a1"), Company, "Loop A", null, Guid.Parse("0000b600-0000-0000-0000-0000000000a2"), Now);
        var loopB = TeamEntity.Create(Guid.Parse("0000b600-0000-0000-0000-0000000000a2"), Company, "Loop B", null, loopA.Id, Now);

        var outcome = TeamEdit.ValidateEdit(new TeamInput(null, "Engineering", loopA.Id), Engineering, [Engineering, loopA, loopB]);

        Assert.That(outcome, Is.TypeOf<TeamEdit.Outcome.Valid>());
    }

    [Test]
    public void Should_ReportEveryField_When_SeveralAreWrong()
    {
        var errors = Errors(TeamEdit.ValidateCreate(new TeamInput(new string('d', 2001), " ", PlatformId), [Engineering]));

        Assert.That(errors.Keys, Is.EquivalentTo(new[] { "name", "description", "parentTeamId" }));
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(TeamEdit.Outcome outcome) =>
        ((TeamEdit.Outcome.Invalid)outcome).Errors;
}
