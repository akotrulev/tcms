using Tcms.Execution.Executions;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Executions;

[TestFixture]
public sealed class BulkAssignRulesTests
{
    private static readonly Guid Ana = TestIds.Of(1);
    private static readonly Guid Ben = TestIds.Of(2);
    private static readonly Guid Stranger = TestIds.Of(3);
    private static readonly Guid Row = TestIds.Of(10);

    private static BulkAssignBody Body(string? action, Guid? one = null, IReadOnlyList<Guid>? many = null) =>
        new(action, [Row], null, new BulkAssignPayloadBody(one, many));

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(BulkAssignBody body) =>
        BulkAssignRules.Validate(body, new HashSet<Guid> { Ana, Ben }).ToDictionary();

    [Test]
    public void Should_Preview_When_DryRunIsLeftOut()
    {
        Assert.That(Body("ASSIGN").Previewing, Is.True);
        Assert.That((Body("ASSIGN") with { DryRun = false }).Previewing, Is.False);
    }

    [Test]
    public void Should_Pass_When_ASelectionIsAssignedToNobody()
    {
        Assert.That(Errors(new BulkAssignBody("ASSIGN", [Row], false, null)), Is.Empty);
    }

    [TestCase(0, "Select at least one row of the checklist.")]
    [TestCase(501, "Assign at most 500 rows at a time.")]
    public void Should_RefuseTheSelection_When_ItIsEmptyOrTooLarge(int rows, string message)
    {
        var body = new BulkAssignBody("ASSIGN", [.. Enumerable.Range(1, rows).Select(TestIds.Of)], null, null);

        Assert.That(Errors(body)["executionIds"], Is.EqualTo(new[] { message }));
    }

    [Test]
    public void Should_CountEachRowOnce_When_TheSelectionRepeatsOne()
    {
        var body = new BulkAssignBody("ASSIGN", [.. Enumerable.Repeat(Row, 501)], null, null);

        Assert.That(Errors(body), Is.Empty);
    }

    [TestCase(null, "Choose whether to assign or to distribute.")]
    [TestCase("assign", "Unknown action.")]
    public void Should_RefuseTheAction_When_ItNamesNeitherMove(string? action, string message)
    {
        var errors = Errors(Body(action));

        Assert.That(errors["action"], Is.EqualTo(new[] { message }));
    }

    [Test]
    public void Should_RefuseAListAndAStranger_When_Assigning()
    {
        var errors = Errors(Body("ASSIGN", Stranger, [Ana]));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "payload.assigneeIds", "payload.assigneeId" }));
    }

    [Test]
    public void Should_NameTheStrangers_When_Distributing()
    {
        var errors = Errors(Body("DISTRIBUTE", Ana, [Ana, Stranger]));

        Assert.Multiple(() =>
        {
            Assert.That(errors.Keys, Is.EqualTo(new[] { "payload.assigneeId", "payload.assigneeIds" }));
            Assert.That(
                errors["payload.assigneeIds"],
                Is.EqualTo(new[] { $"These people are not members of this company: {Stranger:D}" }));
        });
    }

    [TestCase(0, "Choose at least one person.")]
    [TestCase(51, "Distribute across at most 50 people.")]
    public void Should_RefuseThePeople_When_ThereAreNoneOrTooMany(int people, string message)
    {
        var body = Body("DISTRIBUTE", many: [.. Enumerable.Range(1, people).Select(TestIds.Of)]);

        Assert.That(Errors(body)["payload.assigneeIds"], Is.EqualTo(new[] { message }));
    }

    [Test]
    public void Should_AskAboutNobody_When_TheListIsPastTheCapOrTheActionIsUnknown()
    {
        var many = Enumerable.Range(1, 51).Select(TestIds.Of).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(BulkAssignRules.Candidates(Body("DISTRIBUTE", many: many)), Is.Empty);
            Assert.That(BulkAssignRules.Candidates(Body("SHUFFLE", Ana, [Ana])), Is.Empty);
            Assert.That(BulkAssignRules.Candidates(Body("ASSIGN")), Is.Empty);
            Assert.That(BulkAssignRules.Candidates(Body("ASSIGN", Ana)), Is.EqualTo(new[] { Ana }));
            Assert.That(BulkAssignRules.Candidates(Body("DISTRIBUTE", many: [Ana, Ana, Ben])), Is.EqualTo(new[] { Ana, Ben }));
        });
    }

    [Test]
    public void Should_DealRoundRobinInTheCallersOrder_When_Distributing()
    {
        Guid[] rows = [TestIds.Of(11), TestIds.Of(12), TestIds.Of(13)];

        var landed = BulkAssignRules.Destinations(rows, Body("DISTRIBUTE", many: [Ben, Ana, Ben]));

        Assert.That(rows.Select(row => landed[row]), Is.EqualTo(new Guid?[] { Ben, Ana, Ben }));
    }

    [Test]
    public void Should_SendEveryRowToTheOnePerson_When_Assigning()
    {
        Guid[] rows = [TestIds.Of(11), TestIds.Of(12)];

        var landed = BulkAssignRules.Destinations(rows, Body("ASSIGN", Ana));

        Assert.That(rows.Select(row => landed[row]), Is.EqualTo(new Guid?[] { Ana, Ana }));
    }
}
