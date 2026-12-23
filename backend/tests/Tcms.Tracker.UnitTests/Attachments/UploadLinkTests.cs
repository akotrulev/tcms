using Tcms.Tracker.Attachments;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>A link takes one file for 15 minutes, and its secret is 43 base64url characters kept only as a digest.</summary>
[TestFixture]
public sealed class UploadLinkTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private static UploadLink Link() => UploadLink.Issue(
        new Guid("00000000-0000-7000-8000-000000000001"), new Guid("00000000-0000-7000-8000-000000000002"),
        default, default, default, Issued);

    [Test]
    public void Should_Expire15MinutesOn_When_ALinkIsIssued() =>
        Assert.That(Link().ExpiresAt, Is.EqualTo(Issued.UtcDateTime.AddMinutes(15)));

    [Test]
    public void Should_TieTheLinkToTheProjectAndNoIssue_When_AProjectLinkIsIssued()
    {
        var project = new Guid("00000000-0000-7000-8000-000000000003");
        var user = new Guid("00000000-0000-7000-8000-000000000004");

        var link = UploadLink.ForProject(Link().Id, Link().CompanyId, project, user, Issued);

        Assert.That(
            (link.ProjectId, link.IssueId, link.CreatedBy, link.ExpiresAt),
            Is.EqualTo((project, (Guid?)null, user, Issued.UtcDateTime.AddMinutes(15))));
    }

    [TestCase(0, true)]
    [TestCase(899, true)]
    [TestCase(900, false)]
    [TestCase(901, false)]
    public void Should_TakeAFileOnlyBeforeItExpires_When_AskedSecondsAfterIssue(int seconds, bool takes) =>
        Assert.That(Link().TakesAFileAt(Issued.AddSeconds(seconds)), Is.EqualTo(takes));

    [Test]
    public void Should_IndexTheLinkByItsDigestAndCompany_When_ALookupIsMade()
    {
        var link = Link();

        var lookup = UploadLinkLookup.For("digest", link);

        Assert.Multiple(() =>
        {
            Assert.That(lookup.TokenHash, Is.EqualTo("digest"));
            Assert.That(lookup.LinkId, Is.EqualTo(link.Id));
            Assert.That(lookup.CompanyId, Is.EqualTo(link.CompanyId));
        });
    }

    [Test]
    public void Should_Mint43Base64UrlCharacters_When_ASecretIsAskedFor() =>
        Assert.That(UploadLinkSecret.Mint(), Does.Match("^[A-Za-z0-9_-]{43}$"));

    [Test]
    public void Should_MintADifferentSecret_When_AskedAgain()
    {
        var secrets = Enumerable.Range(0, 100).Select(_ => UploadLinkSecret.Mint()).ToList();

        Assert.That(secrets, Is.Unique);
    }

    [TestCase(42, false)]
    [TestCase(43, true)]
    [TestCase(44, false)]
    public void Should_TakeOnly43CharactersForASecret_When_AStringIsPresented(int length, bool shaped) =>
        Assert.That(UploadLinkSecret.IsShaped(new string('A', length)), Is.EqualTo(shaped));

    [Test]
    public void Should_TakeNoOtherAlphabetForASecret_When_AStringIsPresented() =>
        Assert.That(UploadLinkSecret.IsShaped(new string('!', 43)), Is.False);

    [Test]
    public void Should_KeepTheSecretAsLowerCaseHexSha256_When_ItIsDigested() =>
        Assert.That(
            UploadLinkSecret.Digest("abc"),
            Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));

    [TestCase("https://tcms.example.com")]
    [TestCase("https://tcms.example.com/")]
    public void Should_PutTheLinkOnThePublicOrigin_When_ItIsRendered(string origin) =>
        Assert.That(
            UploadLinkService.UrlOf(new Uri(origin), "secret"),
            Is.EqualTo("https://tcms.example.com/api/v1/upload-links/secret"));
}
