using Tcms.Http.Contract;
using Tcms.Tracker.Agent;
using DocLinkView = Tcms.Http.Contract.IssueDocLink;
using IssueView = Tcms.Http.Contract.Issue;

namespace Tcms.Tracker.UnitTests.Agent;

[TestFixture]
public sealed class AgentContextTests
{
    private static DocLinkView Link(string? excerpt, string? pageTitle, string? url) =>
        new(excerpt, null, url, default, null, null, pageTitle, IssueDocLinkRelationship.VERIFIES, false,
            IssueDocLinkTargetKind.DOC_BLOCK);

    private static IssueView Issue(string? parentKey, string? epicKey) => new(
        [], false, [], null, null, [], null, null, "acme-3", [], null, default, null, null, null, epicKey, null, null, [], "ACME-3", [], null, false, [], [], false, parentKey, null,
        Priority.MEDIUM, default, "ACME", null, null, [], null, null, null, 3, false, null, null, null, new IssueStatusRef(default, default, "New", 0, null), default,
        [], null, null, "A title", new IssueTypeRef(true, default, IssueLevel.TASK, "Task"), default, [], []);

    [Test]
    public void Should_QuoteOnlyLinksThatCarryText_When_TheExcerptsAreChosen()
    {
        var excerpts = AgentContextService.Excerpts(
            [Link("Cards expire.", "Expired cards", null), Link(null, "Empty", null), Link("  ", "Blank", null)]);

        Assert.That(excerpts.Select(excerpt => excerpt.Title), Is.EqualTo(new[] { "Expired cards" }));
    }

    [Test]
    public void Should_TitleAnExcerptByItsUrl_When_ThereIsNoPage() =>
        Assert.That(
            AgentContextService.Excerpts([Link("Quoted.", null, "https://example.test/spec")]).Single().Title,
            Is.EqualTo("https://example.test/spec"));

    [TestCase("ACME-2", "ACME-1", "ACME-2")]
    [TestCase("ACME-1", "ACME-1", null)]
    [TestCase(null, null, null)]
    public void Should_ReadAStoryOnlyFromAParentThatIsNotTheEpic(string? parentKey, string? epicKey, string? story) =>
        Assert.That(AgentContextService.StoryKey(Issue(parentKey, epicKey)), Is.EqualTo(story));
}
