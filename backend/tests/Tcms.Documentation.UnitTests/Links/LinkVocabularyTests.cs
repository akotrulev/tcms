using Tcms.Documentation.Links;
using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary>The words a link is described in, the address it may store and the row each target kind makes.</summary>
[TestFixture]
public sealed class LinkVocabularyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [TestCase(" verifies ", "VERIFIES")]
    [TestCase("Derived_From", "DERIVED_FROM")]
    [TestCase("REFERENCES", "REFERENCES")]
    [TestCase("PROVES", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Should_ReadTheRelationship_When_ItIsOneOfThree(string? submitted, string? read) =>
        Assert.That(LinkRelationships.Parse(submitted), Is.EqualTo(read));

    [TestCase("test_case", "TEST_CASE")]
    [TestCase(" SUITE", "SUITE")]
    [TestCase("Issue", "ISSUE")]
    [TestCase("DEFECT", null)]
    [TestCase(null, null)]
    public void Should_ReadTheSource_When_ItIsOneOfThree(string? submitted, string? read) =>
        Assert.That(LinkSourceTypes.Parse(submitted), Is.EqualTo(read));

    [TestCase("https://wiki.acme.test/refunds?a=1#top", null)]
    [TestCase("  HTTP://wiki.acme.test  ", null)]
    [TestCase("   ", "absent")]
    [TestCase(null, "absent")]
    [TestCase("not an address", "That is not a valid address.")]
    [TestCase(":refunds", "That is not a valid address.")]
    [TestCase("https://wiki.acme.test/%zz", "That is not a valid address.")]
    [TestCase("https://[", "That is not a valid address.")]
    [TestCase("data:text/html,x", "Links must start with http:// or https://.")]
    [TestCase("wiki.acme.test/refunds", "Links must start with http:// or https://.")]
    [TestCase("https:///refunds", "That address names no site.")]
    [TestCase("https:refunds", "That address names no site.")]
    public void Should_StoreOnlyAWebAddress_When_ALinkNamesOne(string? submitted, string? refusal) =>
        Assert.That(LinkUrl.Refusal(submitted, "absent"), Is.EqualTo(refusal));

    [Test]
    public void Should_CarryTheColumnsOfItsKind_When_ALinkIsMade()
    {
        var (id, company, source, author) = (Id(1), Id(2), Id(3), Id(4));

        var block = DocLink.ToBlock(id, company, "SUITE", source, Id(5), "VERIFIES", author, Now);
        var git = DocLink.ToGit(id, company, "TEST_CASE", source, "acme/repo", "a.cs", 1, 2, "4f9c2b1", "VERIFIES", author, Now);
        var url = DocLink.ToUrl(id, company, "TEST_CASE", source, "https://a.test", "REFERENCES", author, Now);
        var issue = DocLink.ToIssue(id, company, "TEST_CASE", source, "JIRA", "a.test", "10001", "https://a.test/1", "REFERENCES", author, Now);

        Assert.Multiple(() =>
        {
            Assert.That((block.TargetKind, block.TargetBlockId, block.ExternalUrl), Is.EqualTo(("DOC_BLOCK", (Guid?)Id(5), (string?)null)));
            Assert.That((block.Id, block.CompanyId, block.SourceType, block.SourceId), Is.EqualTo((id, company, "SUITE", source)));
            Assert.That((block.CreatedAt, block.CreatedBy, block.UpdatedAt), Is.EqualTo((Now.UtcDateTime, (Guid?)author, (DateTime?)null)));
            Assert.That(
                (git.TargetKind, git.ExternalRepo, git.ExternalPath, git.ExternalLineStart, git.ExternalLineEnd, git.ExternalCommitSha),
                Is.EqualTo(("EXTERNAL_GIT", "acme/repo", "a.cs", (int?)1, (int?)2, "4f9c2b1")));
            Assert.That((git.TargetBlockId, git.ExternalUrl), Is.EqualTo(((Guid?)null, (string?)null)));
            Assert.That((url.TargetKind, url.ExternalUrl, url.ExternalRepo), Is.EqualTo(("EXTERNAL_URL", "https://a.test", (string?)null)));
            Assert.That(
                (issue.TargetKind, issue.ExternalProvider, issue.ExternalHost, issue.ExternalIssueId, issue.ExternalUrl),
                Is.EqualTo(("EXTERNAL_ISSUE", "JIRA", "a.test", "10001", "https://a.test/1")));
        });
    }

    [Test]
    public void Should_StampNothing_When_ALinkIsRelabelledToWhatItSays()
    {
        var link = DocLink.ToUrl(Id(1), Id(2), "TEST_CASE", Id(3), "https://a.test", "VERIFIES", Id(4), Now);

        var changed = link.Relabel("VERIFIES", Id(5), Now.AddHours(1));

        Assert.That((changed, link.UpdatedAt, link.UpdatedBy), Is.EqualTo((false, (DateTime?)null, (Guid?)null)));
    }

    [Test]
    public void Should_StampWhoAndWhen_When_ALinkIsRelabelled()
    {
        var link = DocLink.ToUrl(Id(1), Id(2), "TEST_CASE", Id(3), "https://a.test", "VERIFIES", Id(4), Now);

        var changed = link.Relabel("REFERENCES", Id(5), Now.AddHours(1));

        Assert.That(
            (changed, link.Relationship, link.UpdatedAt, link.UpdatedBy),
            Is.EqualTo((true, "REFERENCES", (DateTime?)Now.AddHours(1).UtcDateTime, (Guid?)Id(5))));
    }

    private static Guid Id(int n) => new($"00000000-0000-0000-0000-{n:D12}");
}
