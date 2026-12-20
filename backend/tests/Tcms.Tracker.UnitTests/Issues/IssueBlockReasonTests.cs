using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

[TestFixture]
public sealed class IssueBlockReasonTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_NameReason_When_NoneIsGiven(string? sent)
    {
        var (reason, errors) = IssueBlockService.ReasonOf(sent);

        Assert.Multiple(() =>
        {
            Assert.That(reason, Is.Null);
            Assert.That(errors!.Keys, Is.EqualTo(new[] { "reason" }));
        });
    }

    [Test]
    public void Should_NameReason_When_ItIsOver500Characters()
    {
        var (reason, errors) = IssueBlockService.ReasonOf(new string('a', 501));

        Assert.Multiple(() =>
        {
            Assert.That(reason, Is.Null);
            Assert.That(errors!["reason"], Is.EqualTo(new[] { "Keep the reason to 500 characters or fewer." }));
        });
    }

    [TestCase(1)]
    [TestCase(500)]
    public void Should_KeepTheWholeReason_When_ItIsOneToFiveHundredCharacters(int length) =>
        Assert.That(IssueBlockService.ReasonOf(new string('a', length)).Reason, Has.Length.EqualTo(length));

    [Test]
    public void Should_TrimTheReason_When_ItHasSurroundingSpace() =>
        Assert.That(IssueBlockService.ReasonOf("  Waiting on the key \n").Reason, Is.EqualTo("Waiting on the key"));
}
