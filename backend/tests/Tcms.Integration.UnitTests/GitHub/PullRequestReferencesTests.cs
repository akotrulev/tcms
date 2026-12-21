using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>Every naming row of plan 038 §2, for the project key <c>ACME</c>.</summary>
[TestFixture]
public sealed class PullRequestReferencesTests
{
    private const string Key = "ACME";

    private static IReadOnlyList<(string Key, bool Delivers)> Named(string title, string branch = "work", string? description = null) =>
        [.. PullRequestReferences.Of(Key, title, branch, description).Select(reference => (reference.IssueKey, reference.Delivers))];

    [TestCase("ACME-124 fix the login")]
    [TestCase("acme-124 fix the login")]
    [TestCase("Acme-124 fix the login")]
    [TestCase("Fix the login (ACME-124)")]
    [TestCase("[ACME-124] fix the login")]
    [TestCase("fix_ACME-124_login")]
    [TestCase("ACME-124")]
    [TestCase("ACME-124_login")]
    public void Should_Deliver_When_TheTitleNamesTheKeyInAnyCase(string title)
    {
        Assert.That(Named(title), Is.EqualTo(new[] { ("ACME-124", true) }));
    }

    [TestCase("acme-124-fix-login")]
    [TestCase("feature/acme-124-fix-login")]
    [TestCase("ACME-124")]
    [TestCase("users/milo/ACME-124_login")]
    public void Should_Deliver_When_TheHeadBranchNamesTheKey(string branch)
    {
        Assert.That(Named("Change", branch), Is.EqualTo(new[] { ("ACME-124", true) }));
    }

    [TestCase("close")]
    [TestCase("closes")]
    [TestCase("closed")]
    [TestCase("fix")]
    [TestCase("fixes")]
    [TestCase("fixed")]
    [TestCase("resolve")]
    [TestCase("resolves")]
    [TestCase("resolved")]
    [TestCase("Closes")]
    [TestCase("FIXES")]
    public void Should_Deliver_When_TheDescriptionNamesTheKeyAfterAClosingWord(string word)
    {
        Assert.That(Named("Change", "work", $"This {word} ACME-124."), Is.EqualTo(new[] { ("ACME-124", true) }));
    }

    [TestCase("Closes: ACME-124")]
    [TestCase("Closes : ACME-124")]
    [TestCase("closes:ACME-124")]
    [TestCase("Fixes\tACME-124")]
    [TestCase("Some text\nResolves ACME-124\nmore")]
    public void Should_Deliver_When_TheClosingWordTakesAColonOrWhitespace(string description)
    {
        Assert.That(Named("Change", "work", description), Is.EqualTo(new[] { ("ACME-124", true) }));
    }

    [TestCase("See ACME-124 for the background")]
    [TestCase("Related to ACME-124")]
    [TestCase("prefixes ACME-124")]
    [TestCase("Closes\nACME-124")]
    [TestCase("Fixed, ACME-124")]
    public void Should_Mention_When_TheDescriptionNamesTheKeyWithNoClosingWordBefore(string description)
    {
        Assert.That(Named("Change", "work", description), Is.EqualTo(new[] { ("ACME-124", false) }));
    }

    [TestCase("XACME-124")]
    [TestCase("ACME-124x")]
    [TestCase("fixesACME-124")]
    [TestCase("1ACME-124")]
    [TestCase("ACME-1245678901")]
    [TestCase("ACME-007")]
    [TestCase("ACME-0")]
    [TestCase("ACME124")]
    [TestCase("ACME-")]
    [TestCase("OTHER-124")]
    public void Should_NameNothing_When_TheKeyIsInsideALongerWordOrIsNotAKeyOfTheProject(string text)
    {
        Assert.That(Named(text), Is.Empty);
    }

    [Test]
    public void Should_NameNothingInTheDescriptionToo_When_TheKeyIsInsideALongerWord()
    {
        Assert.That(Named("Change", "work", "Fixes XACME-1 and ACME-2x"), Is.Empty);
    }

    [Test]
    public void Should_Mention_When_TheTitleStartsWithRevert()
    {
        Assert.That(Named("Revert \"ACME-124 fix the login\"", "revert-acme-124"), Is.EqualTo(new[] { ("ACME-124", false) }));
    }

    [Test]
    public void Should_Mention_When_ARevertDescriptionUsesAClosingWord()
    {
        Assert.That(Named("Revert \"Change\"", "work", "Closes ACME-124"), Is.EqualTo(new[] { ("ACME-124", false) }));
    }

    [TestCase("Revert ACME-124")]
    [TestCase("revert \"ACME-124\"")]
    [TestCase("  Revert \"ACME-124\"")]
    public void Should_Deliver_When_TheTitleDoesNotStartWithRevertAndAQuote(string title)
    {
        Assert.That(Named(title), Is.EqualTo(new[] { ("ACME-124", true) }));
    }

    [Test]
    public void Should_ListEachIssueOnceInTheOrderFirstSeen_When_SeveralAreNamed()
    {
        var named = Named("ACME-3 and ACME-1", "acme-2-and-acme-3", "ACME-9 and ACME-1");

        Assert.That(named, Is.EqualTo(new[] { ("ACME-3", true), ("ACME-1", true), ("ACME-2", true), ("ACME-9", false) }));
    }

    [Test]
    public void Should_Deliver_When_OnePlaceDeliversAnIssueAnotherOnlyMentions()
    {
        Assert.That(Named("Change", "work", "Mentions ACME-5, and closes ACME-5 too"), Is.EqualTo(new[] { ("ACME-5", true) }));
    }

    [Test]
    public void Should_DeliverOnlyTheFirstKeyAfterTheClosingWord_When_TheDescriptionListsSeveral()
    {
        Assert.That(
            Named("Change", "work", "Fixes ACME-1, ACME-2"),
            Is.EqualTo(new[] { ("ACME-1", true), ("ACME-2", false) }));
    }

    [Test]
    public void Should_IgnoreAnotherProjectsKey_When_BothAreNamed()
    {
        Assert.That(Named("ACME-1 OTHER-2 ACME-3"), Is.EqualTo(new[] { ("ACME-1", true), ("ACME-3", true) }));
    }

    [Test]
    public void Should_KeepTheProjectKeyAsGiven_When_TheTextWritesItInAnotherCase()
    {
        var named = PullRequestReferences.Of("Acme", "acme-7", "work", null);

        Assert.That(named, Is.EqualTo(new[] { new PullRequestReference("Acme-7", true) }));
    }

    [Test]
    public void Should_TakeAKeyWithRegexCharacters_When_TheProjectKeyHasThem()
    {
        var named = PullRequestReferences.Of("A.B", "A.B-1 and AXB-2", "work", null);

        Assert.That(named, Is.EqualTo(new[] { new PullRequestReference("A.B-1", true) }));
    }

    [Test]
    public void Should_ReadAnEmptyTitleBranchAndDescription_As_NoReferences()
    {
        Assert.That(PullRequestReferences.Of(Key, string.Empty, string.Empty, string.Empty), Is.Empty);
    }

    [Test]
    public void Should_RefuseABlankProjectKey()
    {
        Assert.That(() => PullRequestReferences.Of(" ", "ACME-1", "work", null), Throws.ArgumentException);
    }
}
