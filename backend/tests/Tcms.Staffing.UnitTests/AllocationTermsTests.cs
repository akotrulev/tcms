using System.Text.Json;
using Tcms.Http;

namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class AllocationTermsTests
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);
    private static readonly AllocationTerms Stored = new(50, Mon, Fri, "Checkout rework");

    [TestCase(1)]
    [TestCase(100)]
    public void Should_Stand_When_TheShareIsFromOneToAHundred(int percent) =>
        Assert.That(
            AllocationTerms.Validate(percent, Mon, Mon, null).Terms,
            Is.EqualTo(new AllocationTerms(percent, Mon, Mon, null)));

    [TestCase(0)]
    [TestCase(101)]
    public void Should_RefuseTheShare_When_ItIsOutsideOneToAHundred(int percent) =>
        Assert.That(
            AllocationTerms.Validate(percent, Mon, Fri, null).Refusal?.Message,
            Does.StartWith("An allocation runs from 1 to 100% of one person's own capacity."));

    [Test]
    public void Should_AskForBothDays_When_TheFirstIsMissing() =>
        Assert.That(
            AllocationTerms.Validate(50, null, Fri, null).Refusal,
            Is.EqualTo(("startsOn", "An allocation needs a first and a last day.")));

    [Test]
    public void Should_AskForBothDays_When_TheLastIsMissing() =>
        Assert.That(AllocationTerms.Validate(50, Mon, null, null).Refusal?.Field, Is.EqualTo("startsOn"));

    [Test]
    public void Should_RefuseTheRange_When_ItEndsBeforeItStarts() =>
        Assert.That(
            AllocationTerms.Validate(50, Fri, Mon, null).Refusal,
            Is.EqualTo(("endsOn", "The last day cannot be before the first.")));

    [Test]
    public void Should_KeepEverything_When_ThePatchIsEmpty() => Assert.That(Patched("{}"), Is.EqualTo(Stored));

    [Test]
    public void Should_ReplaceWhatWasSent_When_ThePatchNamesEveryMember() =>
        Assert.That(
            Patched("""{"percent":80,"startsOn":"2026-09-08","endsOn":"2026-09-09","note":"Half of it"}"""),
            Is.EqualTo(new AllocationTerms(80, Mon.AddDays(1), Mon.AddDays(2), "Half of it")));

    [Test]
    public void Should_KeepThePercentAndTheDays_When_TheyAreSentAsNull() =>
        Assert.That(Patched("""{"percent":null,"startsOn":null,"endsOn":null}"""), Is.EqualTo(Stored));

    [Test]
    public void Should_ClearTheNote_When_ItIsSentAsNull() => Assert.That(Patched("""{"note":null}""").Note, Is.Null);

    [Test]
    public void Should_KeepThePercent_When_TheMemberIsSpeltInAnotherCase() =>
        Assert.That(Patched("""{"Percent":80}""").Percent, Is.EqualTo(50));

    private static AllocationTerms Patched(string json)
    {
        using var document = JsonDocument.Parse(json);
        var sent = new PatchBody(document.RootElement.Clone());
        return Stored.Patched(sent.As<AllocationPatchBody>(), sent);
    }
}
