using Microsoft.Extensions.DependencyInjection;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>What the redeemer decides without a database: the name a send gives its file, and a token that could be no link.</summary>
[TestFixture]
public sealed class UploadLinkRedeemerTests
{
    [TestCase("trace.log", "trace.log")]
    [TestCase("..%2F..%2Fetc%2Fpasswd", "passwd")]
    [TestCase("C%3A%5Cshots%5Cscreen.png", "screen.png")]
    [TestCase("sn%C3%ADmek%20obrazovky.png", "snímek obrazovky.png")]
    public void Should_DecodeThenKeepTheLastSegment_When_TheHeaderNamesAFile(string sent, string stored) =>
        Assert.That(UploadLinkRedeemer.NameOf(sent), Is.EqualTo(stored));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase("a%00b.txt")]
    [TestCase("a%0D%0Ab.txt")]
    public void Should_GiveNoName_When_TheHeaderHoldsNone(string? sent) =>
        Assert.That(UploadLinkRedeemer.NameOf(sent), Is.Null);

    [Test]
    public async Task Should_AnswerUnknownWithoutAQuery_When_TheTokenCouldBeNoSecret()
    {
        await using var provider = TrackerServices.Build();
        await using var content = new MemoryStream();

        var redemption = await provider.GetRequiredService<UploadLinkRedeemer>()
            .RedeemAsync("short", new SentFile("trace.log", "text/plain", 1, content), CancellationToken.None);

        Assert.That(redemption, Is.TypeOf<LinkRedemption.Unknown>());
    }
}
