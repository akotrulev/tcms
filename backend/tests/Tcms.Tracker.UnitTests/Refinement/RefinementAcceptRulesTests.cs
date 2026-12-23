using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Refinement;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>What of an accept is read from its request, and what each waiting item is then to be written as.</summary>
[TestFixture]
public sealed class RefinementAcceptRulesTests
{
    private static readonly Guid ItemId = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid OtherItem = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid Mobile = new("00000000-0000-0000-0000-0000000000aa");

    private static readonly AcceptFacts Facts = new(
        [Filings.SubTask, Filings.Story],
        [new ActiveStack(Filings.Backend, "Backend"), new ActiveStack(Filings.Frontend, "Frontend")]);

    private static ItemRow Criterion(string title = "A file over 10 MB is refused") => ItemRow.Propose(
        ItemId, default, default, default, RefinementItemKind.CRITERION, 0, title, null, null, null, "[]", "[]");

    private static ItemRow Task(Guid? stack = null, Guid? type = null, params StoredNeed[] needs) => ItemRow.Propose(
        ItemId, default, default, default, RefinementItemKind.ISSUE, 0, "Parse the CSV file", "Read it.", type ?? Filings.SubTask.Id,
        stack ?? Filings.Backend, RefinementColumns.ToJson(["A quoted comma stays"]), RefinementColumns.ToJson(needs));

    private static AskedItem Asked(
        int at = 0,
        string? title = null,
        string? description = null,
        Guid? typeId = null,
        Guid? stackId = null,
        bool stackSent = false,
        IReadOnlyList<string>? criteria = null,
        IReadOnlyList<RefinementNeedInput>? needs = null) =>
        new(at, new RefinementAcceptItem(criteria, description, ItemId, needs, stackId, title, typeId), stackSent);

    private static (AcceptedItem Item, IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) Resolve(
        ItemRow row, AskedItem asked)
    {
        var errors = new FieldErrors();
        var item = RefinementAcceptRules.Resolve(row, asked, Facts, errors);
        return (item, errors.ToDictionary());
    }

    private static bool TryRead(string body, out IReadOnlyList<AskedItem>? asked, out IEnumerable<string>? fields)
    {
        var element = JsonDocument.Parse(body).RootElement;
        var input = element.Deserialize<RefinementAcceptInput>(TcmsJson.Options)!;
        var read = RefinementAcceptRules.TryReadRequest(element, input, out asked, out var refused);
        fields = refused?.Keys;
        return read;
    }

    private static string Items(int count) =>
        $$"""{"items":[{{string.Join(',', Enumerable.Repeat($$"""{"itemId":"{{ItemId}}"}""", count))}}]}""";

    [TestCase("{}")]
    [TestCase("""{"items":[]}""")]
    public void Should_RefuseTheList_When_ItNamesNothing(string body)
    {
        TryRead(body, out _, out var fields);

        Assert.That(fields, Is.EqualTo(new[] { "items" }));
    }

    [Test]
    public void Should_RefuseTheList_When_ItNames28ItemsThatAreOne()
    {
        TryRead(Items(28), out _, out var fields);

        Assert.That(fields, Is.EqualTo(new[] { "items" }));
    }

    [Test]
    public void Should_NameTheItemOnce_When_ItIsRepeatedWithinTheLimit()
    {
        TryRead(Items(27), out var asked, out _);

        Assert.That(asked?.Select(one => one.At), Is.EqualTo(new[] { 0 }));
    }

    [Test]
    public void Should_NameTheEmptyPlace_When_AnItemIsNull()
    {
        TryRead($$"""{"items":[{"itemId":"{{ItemId}}"},null]}""", out _, out var fields);

        Assert.That(fields, Is.EqualTo(new[] { "items[1]" }));
    }

    [TestCase("", false)]
    [TestCase(""","stackId":null""", true)]
    [TestCase(""","StackID":null""", true)]
    public void Should_TellAnAbsentStackFromANullOne(string member, bool sent)
    {
        TryRead($$"""{"items":[{"itemId":"{{ItemId}}"{{member}}}]}""", out var asked, out _);

        Assert.That(asked?.Single().StackSent, Is.EqualTo(sent));
    }

    [Test]
    public void Should_KeepTheProposal_When_OnlyTheItemIsNamed()
    {
        var (item, _) = Resolve(Task(needs: new StoredNeed(OtherItem, null)), Asked());

        Assert.That(
            (item.Title, item.Description, item.TypeId, item.StackId, item.Criteria.Single(), item.Needs.Single(), item.Edited),
            Is.EqualTo(("Parse the CSV file", "Read it.", (Guid?)Filings.SubTask.Id, (Guid?)Filings.Backend,
                "A quoted comma stays", new StoredNeed(OtherItem, null), false)));
    }

    [Test]
    public void Should_TakeTheTrimmedTitleAndSayItChanged_When_ACriterionIsReworded()
    {
        var (item, _) = Resolve(Criterion(), Asked(title: "  A file over 5 MB is refused  "));

        Assert.That((item.Title, item.Edited), Is.EqualTo(("A file over 5 MB is refused", true)));
    }

    [Test]
    public void Should_TakeTheTitleAlone_When_ACriterionIsSentWithAnIssuesMembers()
    {
        var (item, errors) = Resolve(Criterion(), Asked(typeId: Mobile, stackId: Mobile, stackSent: true, description: "x"));

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty);
            Assert.That((item.TypeId, item.StackId, item.Description, item.Edited), Is.EqualTo(((Guid?)null, (Guid?)null, (string?)null, false)));
        });
    }

    [TestCase("   ")]
    [TestCase("")]
    public void Should_NameTheTitle_When_ItIsEmpty(string title)
    {
        var (_, errors) = Resolve(Criterion(), Asked(at: 3, title: title));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[3].title" }));
    }

    [TestCase(500, false)]
    [TestCase(501, true)]
    public void Should_NameTheTitle_When_ItIsOverItsLimit(int length, bool refused)
    {
        var (_, errors) = Resolve(Task(), Asked(title: new string('x', length)));

        Assert.That(errors.ContainsKey("items[0].title"), Is.EqualTo(refused));
    }

    [Test]
    public void Should_ClearTheDescription_When_AnEmptyOneIsSent()
    {
        var (item, _) = Resolve(Task(), Asked(description: ""));

        Assert.That((item.Description, item.Edited), Is.EqualTo(((string?)null, true)));
    }

    [Test]
    public void Should_NameTheDescription_When_ItIsOverItsLimit()
    {
        var (_, errors) = Resolve(Task(), Asked(description: new string('x', 4001)));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].description" }));
    }

    [Test]
    public void Should_NameTheTypeAlone_When_TheIssueTakesNoChildOfIt()
    {
        var (_, errors) = Resolve(Task(), Asked(typeId: Mobile));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].typeId" }));
    }

    [Test]
    public void Should_NameTheStack_When_TheProposedOneIsNoLongerActive()
    {
        var (_, errors) = Resolve(Task(stack: Mobile), Asked());

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].stackId" }));
    }

    [Test]
    public void Should_NameTheStack_When_TheOneSentIsNotActive()
    {
        var (_, errors) = Resolve(Task(), Asked(stackId: Mobile, stackSent: true));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].stackId" }));
    }

    [Test]
    public void Should_ClearTheStack_When_NullIsSent()
    {
        var (item, _) = Resolve(Task(), Asked(stackSent: true));

        Assert.That((item.StackId, item.Edited), Is.EqualTo(((Guid?)null, true)));
    }

    [Test]
    public void Should_TakeTheStackSent()
    {
        var (item, _) = Resolve(Task(), Asked(stackId: Filings.Frontend, stackSent: true));

        Assert.That((item.StackId, item.Edited), Is.EqualTo(((Guid?)Filings.Frontend, true)));
    }

    [Test]
    public void Should_DropTheProposedStack_When_TheNewTypeTakesNone()
    {
        var (item, errors) = Resolve(Task(), Asked(typeId: Filings.Story.Id));

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty);
            Assert.That(item.StackId, Is.Null);
        });
    }

    [Test]
    public void Should_NameTheStack_When_OneIsSentForATypeThatTakesNone()
    {
        var (_, errors) = Resolve(Task(), Asked(typeId: Filings.Story.Id, stackId: Filings.Backend, stackSent: true));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].stackId" }));
    }

    [TestCase(8, false)]
    [TestCase(9, true)]
    public void Should_NameTheCriteria_When_ThereAreTooMany(int count, bool refused)
    {
        var (_, errors) = Resolve(Task(), Asked(criteria: Filings.Numbered("Check", count)));

        Assert.That(errors.ContainsKey("items[0].criteria"), Is.EqualTo(refused));
    }

    [Test]
    public void Should_NameTheCriteria_When_OneIsOverItsLimit()
    {
        var (_, errors) = Resolve(Task(), Asked(criteria: [new string('x', 501)]));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].criteria" }));
    }

    [Test]
    public void Should_TakeTheCriteriaSentWithoutBlanks()
    {
        var (item, _) = Resolve(Task(), Asked(criteria: [" Blank lines are skipped ", "  "]));

        Assert.That(item.Criteria, Is.EqualTo(new[] { "Blank lines are skipped" }));
    }

    [Test]
    public void Should_RemoveEveryNeed_When_AnEmptyListIsSent()
    {
        var (item, _) = Resolve(Task(needs: new StoredNeed(OtherItem, null)), Asked(needs: []));

        Assert.That((item.Needs.Count, item.Edited), Is.EqualTo((0, true)));
    }

    [Test]
    public void Should_KeepOnlyTheProposedNeedsNamed()
    {
        var row = Task(needs: [new StoredNeed(OtherItem, null), new StoredNeed(null, "PAY-3"), new StoredNeed(null, "PAY-4")]);

        var (item, _) = Resolve(row, Asked(needs:
        [
            new RefinementNeedInput("pay-3", null),
            new RefinementNeedInput(null, OtherItem),
            new RefinementNeedInput("PAY-9", null),
            new RefinementNeedInput(null, Mobile),
        ]));

        Assert.That(item.Needs, Is.EqualTo(new[] { new StoredNeed(OtherItem, null), new StoredNeed(null, "PAY-3") }));
    }

    [Test]
    public void Should_RemoveAnItemsNeed_When_OnlyAnotherIsKept()
    {
        var row = Task(needs: [new StoredNeed(OtherItem, null), new StoredNeed(null, "PAY-3")]);

        var (item, _) = Resolve(row, Asked(needs: [new RefinementNeedInput("PAY-3", null)]));

        Assert.That(item.Needs, Is.EqualTo(new[] { new StoredNeed(null, "PAY-3") }));
    }

    private static readonly TestCaseData[] NeedsThatNameNotOneThing =
    [
        new TestCaseData((object)new RefinementNeedInput[] { new(null, null) }).SetArgDisplayNames("neither"),
        new TestCaseData((object)new RefinementNeedInput[] { new("PAY-3", OtherItem) }).SetArgDisplayNames("both"),
        new TestCaseData((object)new RefinementNeedInput[] { null! }).SetArgDisplayNames("null"),
    ];

    [TestCaseSource(nameof(NeedsThatNameNotOneThing))]
    public void Should_NameTheNeeds_When_AnEntryDoesNotNameExactlyOne(RefinementNeedInput[] needs)
    {
        var (_, errors) = Resolve(Task(), Asked(needs: needs));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "items[0].needs" }));
    }
}
