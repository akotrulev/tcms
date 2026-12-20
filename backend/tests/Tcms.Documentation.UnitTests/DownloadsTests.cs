namespace Tcms.Documentation.UnitTests;

/// <summary>A download's headers from the two client strings they carry (plan 029 D14).</summary>
[TestFixture]
public sealed class DownloadsTests
{
    [TestCase(Downloads.Attachment, "quarter-plan.xlsx", "attachment; filename=\"quarter-plan.xlsx\"")]
    [TestCase(Downloads.Inline, "a \"b\"\r\n.png", "inline; filename=\"a _b___.png\"")]
    public void Should_KeepTheJavasForm_When_TheFilenameIsAscii(string disposition, string filename, string header) =>
        Assert.That(Downloads.Disposition(disposition, filename), Is.EqualTo(header));

    [TestCase("Screenshot 10.00\u202fAM.png")]
    [TestCase("\u00e9cran.png")]
    [TestCase("tab\there.txt")]
    public void Should_SendOnlyAscii_When_TheFilenameIsNot(string filename)
    {
        var header = Downloads.Disposition(Downloads.Attachment, filename);

        Assert.Multiple(() =>
        {
            // Anything else is a 500 on Kestrel, which TestServer does not show.
            Assert.That(header.All(character => character is >= ' ' and <= '~'), Is.True, header);
            Assert.That(header, Does.StartWith("attachment").And.Contain("filename*=UTF-8''"));
        });
    }

    [TestCase("image/png", "image/png")]
    [TestCase("text/plain; charset=utf-8", "text/plain; charset=utf-8")]
    [TestCase("not a type", "application/octet-stream")]
    [TestCase("text/plain\u00e9", "application/octet-stream")]
    public void Should_ServeGenericBytes_When_TheStoredTypeCannotBeAHeader(string stored, string served) =>
        Assert.That(Downloads.ServedType(stored), Is.EqualTo(served));
}
