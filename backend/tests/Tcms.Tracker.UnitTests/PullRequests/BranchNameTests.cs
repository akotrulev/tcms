using Tcms.Tracker.PullRequests;

namespace Tcms.Tracker.UnitTests.PullRequests;

[TestFixture]
public sealed class BranchNameTests
{
    [TestCase("PRS-1", "Fix login redirect", "prs-1-fix-login-redirect")]
    [TestCase("PRS-1", "  Spaced   out  --  title  ", "prs-1-spaced-out-title")]
    [TestCase("PRS-1", "Café Ünï crash ✓ fix", "prs-1-caf-n-crash-fix")]
    [TestCase("PRS-1", "Ünïcode", "prs-1-n-code")]
    [TestCase("PRS-1", "!!! ???", "prs-1")]
    [TestCase("PRS-1", "", "prs-1")]
    [TestCase("PRS-1", "Follow up PRS-2 on login", "prs-1-follow-up-prs-2-on-login")]
    [TestCase("PRS-1", "Fix the login redirect after a session timeout on mobile Safari ok", "prs-1-fix-the-login-redirect-after-a-session-timeout-on-mobi")]
    [TestCase("PRS-1", "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefghi", "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefghi")]
    [TestCase("PRS-1", "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefghij", "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefghi")]
    [TestCase("PRS-1", "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh x", "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh")]
    public void Should_LowerTheKeyAndTheTitleAsWordsCutToSixty_When_TheTitleIsGiven(string key, string title, string expected) =>
        Assert.That(BranchName.Of(key, title), Is.EqualTo(expected), $"title '{title}'");

    [Test]
    public void Should_Throw_When_TheKeyIsBlank() =>
        Assert.Throws<ArgumentException>(() => BranchName.Of(" ", "title"));
}
