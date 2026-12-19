using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Work;

/// <summary>
/// Issues and derived work composed into one board. Ports the Java <c>work.BoardCompositionTest</c> (plan 030 Q3): issues are
/// filed and walked through the endpoints, the execution and the review are rows.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class BoardCompositionTests : BothBackendsTest
{
    private CompositionBoardWorld world = null!;
    private string dana = string.Empty;
    private string mira = string.Empty;

    [SetUp]
    public async Task SeedTheCompany()
    {
        world = await new CompositionBoardSeeder(Seed, Cancellation).SeedAsync();
        dana = await IssuedSessionAsync(world.Dana, world.CompanyId);
        mira = await IssuedSessionAsync(world.Mira, world.CompanyId);
    }

    private BoardIssueFlow Issues => new(Api.Issues(dana), TrackerRows, world.CompanyId, Cancellation);

    private Task<string> FiledAsync(string title, Guid assignee) => Issues.FiledAsync(world.Storefront, "Task", title, assignee);

    private Task<Guid> IssueIdAsync(string key) => TrackerRows.IssueIdAsync(world.CompanyId, key, Cancellation);

    private Task<IReadOnlyList<BoardCard>> StorefrontBoardAsync(string session, bool mine) =>
        Api.Boards(session).ReadAsync(new BoardQuery { ProjectId = world.Storefront, Mine = mine }, Cancellation);

    private Task<IReadOnlyList<BoardCard>> MyWorkAsync(string session) =>
        Api.Boards(session).ReadAsync(new BoardQuery { Mine = true }, Cancellation);

    private Task<CardAnnotation> AnnotateAsync(Guid issueId, string member, object value) =>
        Api.Boards(dana).AnnotateIssueAsync(issueId, new CaseBody().With(member, value), Cancellation);

    [Test]
    public async Task Should_MixIssuesWithReviewsAndExecutions_When_MyWorkIsRead()
    {
        await FiledAsync("Expired cards decline without a message", world.Dana);
        await Issues.FiledAsync(world.Portal, "Task", "Statement download times out", world.Dana);

        var board = await MyWorkAsync(dana);

        Assert.Multiple(() =>
        {
            Assert.That(
                board.Select(card => card.Kind),
                Does.Contain(BoardCardKind.ISSUE).And.Contains(BoardCardKind.EXECUTION).And.Contains(BoardCardKind.REVIEW));
            Assert.That(
                board.Where(card => card.Kind == BoardCardKind.ISSUE).Select(card => card.ProjectKey),
                Is.EquivalentTo(new[] { "ACME", "BERG" }));
        });
    }

    [Test]
    public async Task Should_MarkEveryCardButTheIssueDerived_When_TheyShareABoard()
    {
        await FiledAsync("Expired cards decline without a message", world.Dana);

        var board = await MyWorkAsync(dana);

        Assert.That(board.Select(card => card.Kind), Does.Contain(BoardCardKind.ISSUE));
        Assert.That(
            board.Select(card => card.Derived),
            Is.EqualTo(board.Select(card => card.Kind != BoardCardKind.ISSUE)));
    }

    [Test]
    public async Task Should_DropTheIssue_When_ItIsDone()
    {
        var key = await FiledAsync("Refund retries twice", world.Dana);
        await Issues.WalkToDoneAsync(world.Storefront, key);

        var board = await MyWorkAsync(dana);

        Assert.That(board.Select(card => card.Id), Does.Not.Contain(key));
    }

    [Test]
    public async Task Should_OfferTheWorkflowsMoves_When_TheCardIsAnIssue()
    {
        var key = await FiledAsync("Currency rounds down", world.Dana);
        await Issues.WalkToInReviewAsync(world.Storefront, key);

        var card = (await MyWorkAsync(dana)).CardFor(key);

        Assert.That(
            card.AllowedTransitions.Select(status => status.Name),
            Is.EquivalentTo(new[] { "Ready for test", "Rework", "Blocked" }));
    }

    [Test]
    public async Task Should_OfferNoMoves_When_TheIssueIsAnEpic()
    {
        var key = await Issues.FiledAsync(world.Storefront, "Epic", "Checkout hardening", world.Dana);

        var card = (await MyWorkAsync(dana)).CardFor(key);

        Assert.That(card.AllowedTransitions, Is.Empty);
    }

    [Test]
    public async Task Should_KeepANoteOffSomebodyElsesCard_When_OnlyItsWriterReadsIt()
    {
        var key = await FiledAsync("Address validation rejects valid postcodes", world.Mira);
        await AnnotateAsync(await IssueIdAsync(key), "note", "ask Mira which postcode set is authoritative");

        var writers = (await StorefrontBoardAsync(dana, mine: false)).CardFor(key);
        var assignees = (await StorefrontBoardAsync(mira, mine: false)).CardFor(key);

        Assert.Multiple(() =>
        {
            Assert.That(writers.Annotation, Is.Not.Null);
            Assert.That(assignees.Annotation, Is.Null);
        });
    }

    [Test]
    public async Task Should_ShowANoteStoredAgainstTheIssueId_When_ItWasWrittenPastTheEndpoint()
    {
        var key = await FiledAsync("Legacy note carried over", world.Dana);
        await Seed.CardAnnotationRowAsync(
            world.CompanyId, world.Dana, "ISSUE", await IssueIdAsync(key), "carried across the upgrade", Cancellation);

        var card = (await StorefrontBoardAsync(dana, mine: true)).CardFor(key);

        Assert.That(card.Annotation?.Note, Is.EqualTo("carried across the upgrade"));
    }

    [Test]
    public async Task Should_MergeTheAnnotation_When_ASecondMemberIsPut()
    {
        var key = await FiledAsync("Keep my note when I flag", world.Dana);
        var issueId = await IssueIdAsync(key);
        await AnnotateAsync(issueId, "note", "do not lose this");

        var merged = await AnnotateAsync(issueId, "flagged", true);

        Assert.Multiple(() =>
        {
            Assert.That(merged.Flagged, Is.True);
            Assert.That(merged.Note, Is.EqualTo("do not lose this"));
        });
    }
}
