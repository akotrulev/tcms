using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class BoardRulesTests
{
    private static readonly IReadOnlyDictionary<Guid, string> Known =
        new Dictionary<Guid, string> { [First] = "New", [Second] = "Done", [Third] = "Blocked" };

    private static BoardColumnInput Column(string name, params Guid[] statuses) =>
        new(statuses.Length > 0 ? statuses[0] : default, null, name, statuses, null);

    private static BoardInput Of(string name, params BoardColumnInput[] columns) => new(columns, name, SwimlaneBy.NONE);

    private static string? TitleOf(BoardInput input) => BoardRules.Refusal(input, Known)?.Title;

    [Test]
    public void Should_AcceptTheBoard_When_ItClaimsASubset() =>
        Assert.That(BoardRules.Refusal(Of("Team", Column("Open", First)), Known), Is.Null);

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_AskForAName_When_TheBoardHasNone(string? name) =>
        Assert.That(TitleOf(Of(name!, Column("Open", First))), Is.EqualTo("A board needs a name"));

    [Test]
    public void Should_AskForAColumn_When_TheBoardHasNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(TitleOf(Of("Team")), Is.EqualTo("A board needs at least one column"));
            Assert.That(TitleOf(new BoardInput(null!, "Team", SwimlaneBy.NONE)), Is.EqualTo("A board needs at least one column"));
        });

    [Test]
    public void Should_AskForAColumnName_When_AColumnHasNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(TitleOf(Of("Team", Column(" ", First))), Is.EqualTo("Every column needs a name"));
            Assert.That(TitleOf(Of("Team", (BoardColumnInput)null!)), Is.EqualTo("Every column needs a name"));
        });

    [Test]
    public void Should_NameTheColumn_When_ItClaimsNothing()
    {
        var none = BoardRules.Refusal(Of("Team", Column(" Open ")), Known);
        var absent = BoardRules.Refusal(Of("Team", new BoardColumnInput(First, null, "Open", null!, null)), Known);

        Assert.Multiple(() =>
        {
            Assert.That(none?.Detail, Is.EqualTo("Column 'Open' claims none, so no card could ever be in it."));
            Assert.That(absent?.Title, Is.EqualTo("Every column claims at least one status"));
        });
    }

    [Test]
    public void Should_CountThem_When_ClaimedStatusesAreNotTheProjects()
    {
        var elsewhere = new Guid("00000000-0000-7000-8000-0000000000ff");

        var refused = BoardRules.Refusal(Of("Team", Column("Open", First, elsewhere), Column("Shut", elsewhere)), Known);

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Title, Is.EqualTo("That is not a status of this project"));
            Assert.That(refused?.Detail, Does.StartWith("1 of the claimed statuses"));
        });
    }

    [Test]
    public void Should_NameThemInOrder_When_StatusesAreClaimedTwice()
    {
        var refused = BoardRules.Refusal(Of("Team", Column("Open", First, Second), Column("Shut", First, Second)), Known);

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Title, Is.EqualTo("One status, one column"));
            Assert.That(refused?.Detail, Does.StartWith("Claimed by more than one column: Done, New."));
        });
    }

    [Test]
    public void Should_RefuseTheDefault_When_TheColumnDoesNotClaimIt()
    {
        var refused = BoardRules.Refusal(Of("Team", new BoardColumnInput(Second, null, "Open", [First], null)), Known);

        Assert.That(refused?.Detail, Does.StartWith("Column 'Open' defaults to a status it does not claim"));
    }
}
