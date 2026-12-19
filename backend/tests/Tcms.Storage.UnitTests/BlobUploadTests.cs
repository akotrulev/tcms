using NSubstitute;
using Tcms.Http;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// The upload value object — the filename reduction, the header escape, the checksum and the key (the Java
/// <c>BlobUploadTest</c>). The traversal and header-injection shapes pass silently when wrong: a
/// <c>Content-Disposition</c> with a line break in it is a well-formed response.
/// </summary>
[TestFixture]
public sealed class BlobUploadTests
{
    private static readonly Guid Company = Guid.Parse("00000000-0000-0000-0000-0000000000c0");
    private static readonly Guid Owner = Guid.Parse("00000000-0000-0000-0000-0000000000e1");

    [TestCase("report.xml", "report.xml")]
    [TestCase("reports/junit/report.xml", "report.xml")]
    [TestCase(@"C:\Users\qa\shot.png", "shot.png")]
    [TestCase("  spaced.txt  ", "spaced.txt")]
    public void Should_KeepTheLastSegment_When_TheFilenameHasPathParts(string raw, string expected)
    {
        Assert.That(BlobUpload.SanitizeFilename(raw), Is.EqualTo(expected));
    }

    [TestCase("../../../etc/passwd", "passwd")]
    [TestCase(@"..\..\..\windows\system32\config\sam", "sam")]
    public void Should_ReduceToTheLeaf_When_TheFilenameIsATraversal(string raw, string expected)
    {
        Assert.That(BlobUpload.SanitizeFilename(raw), Is.EqualTo(expected));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("reports/")]
    [TestCase("reports/   ")]
    public void Should_FallBackToAGenericName_When_NothingUsableIsLeft(string? raw)
    {
        Assert.That(BlobUpload.SanitizeFilename(raw), Is.EqualTo("attachment"));
    }

    [TestCase("quote\"name.txt", "quote_name.txt")]
    [TestCase(@"back\slash.txt", "back_slash.txt")]
    [TestCase("ok.txt\r\nX-Injected: yes", "ok.txt__X-Injected: yes")]
    public void Should_EscapeTheCharacter_When_ItCouldBreakTheHeader(string filename, string expected)
    {
        Assert.That(BlobUpload.HeaderSafeFilename(filename), Is.EqualTo(expected));
    }

    [TestCase("abc", "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [TestCase("", "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
    public void Should_BeLowercaseHexSha256_When_TheChecksumIsComputed(string content, string expected)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);

        Assert.That(new BlobUpload("a.txt", "text/plain", bytes.Length, bytes).Checksum(), Is.EqualTo(expected));
    }

    [Test]
    public void Should_BeCompanyOwnerAndAFreshId_When_AKeyIsBuilt()
    {
        var file = Guid.Parse("0193f000-0000-7000-8000-0000000000f1");
        var ids = Substitute.For<IIdGenerator>();
        ids.NewId().Returns(file);

        Assert.That(BlobUpload.Key(Company, Owner, ids), Is.EqualTo($"{Company}/{Owner}/{file}"));
    }

    [Test]
    public void Should_GiveTwoKeys_When_TheSameOwnerUploadsTwice()
    {
        var ids = Substitute.For<IIdGenerator>();
        ids.NewId().Returns(Guid.Parse("0193f000-0000-7000-8000-0000000000f1"), Guid.Parse("0193f000-0000-7000-8000-0000000000f2"));

        var first = BlobUpload.Key(Company, Owner, ids);
        var second = BlobUpload.Key(Company, Owner, ids);

        Assert.That(second, Is.Not.EqualTo(first), "the second upload would overwrite the first's bytes");
    }
}
