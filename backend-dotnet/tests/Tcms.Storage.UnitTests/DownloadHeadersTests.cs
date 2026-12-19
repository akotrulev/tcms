namespace Tcms.Storage.UnitTests;

/// <summary>A download's headers, made of two client strings.</summary>
[TestFixture]
public sealed class DownloadHeadersTests
{
    [Test]
    public void Should_QuoteThePlainName_When_ItIsAscii() =>
        Assert.That(DownloadHeaders.Disposition("inline", "steps.txt"), Is.EqualTo("inline; filename=\"steps.txt\""));

    [Test]
    public void Should_SendFilenameStarInAscii_When_TheNameIsNot() =>
        Assert.That(
            DownloadHeaders.Disposition("inline", "Überblick.txt"),
            Is.EqualTo("inline; filename=_berblick.txt; filename*=UTF-8''%C3%9Cberblick.txt"));

    [Test]
    public void Should_NeutraliseAQuoteAndALineBreak_When_TheNameHoldsThem() =>
        Assert.That(DownloadHeaders.Disposition("attachment", "a\"b\r\nc.txt"), Is.EqualTo("attachment; filename=\"a_b__c.txt\""));

    [TestCase("text/plain", "text/plain")]
    [TestCase("not a type", "application/octet-stream")]
    [TestCase("text/plain; name=\"Ü\"", "application/octet-stream")]
    public void Should_ServeOnlyATypeThatCanBeAHeader_When_AskedForTheStoredOne(string stored, string served) =>
        Assert.That(DownloadHeaders.ServedType(stored), Is.EqualTo(served));
}
