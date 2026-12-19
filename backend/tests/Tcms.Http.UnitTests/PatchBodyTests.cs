using System.Text.Json;

namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class PatchBodyTests
{
    private sealed record Rename(string Title, int? Estimate);

    [TestCase("title", true)]
    [TestCase("objective", true)]
    [TestCase("estimate", false)]
    public void Should_TellSentFromAbsent_When_AMemberIsNull(string member, bool sent)
    {
        var body = Patch("""{"title":"x","objective":null}""");

        Assert.That(body.Has(member), Is.EqualTo(sent));
    }

    [Test]
    public void Should_HaveNoMembers_When_TheBodyIsNotAnObject()
    {
        var body = Patch("[1]");

        Assert.Multiple(() =>
        {
            Assert.That(body.Has("title"), Is.False);
            Assert.That(body.Members(), Is.Empty);
        });
    }

    [Test]
    public void Should_ListMembersInWireOrder_When_Asked()
    {
        Assert.That(Patch("""{"b":1,"a":2}""").Members(), Is.EqualTo(new[] { "b", "a" }));
    }

    [Test]
    public void Should_ReadTheRequestRecord_When_TheBodyFitsIt()
    {
        Assert.That(Patch("""{"title":"x"}""").As<Rename>().Title, Is.EqualTo("x"));
    }

    [TestCase("""{"title":"x","estimate":"soon"}""")]
    [TestCase("null")]
    public void Should_ThrowMalformedBody_When_TheBodyDoesNotFit(string json)
    {
        var body = Patch(json);

        Assert.Throws<MalformedBodyException>(() => body.As<Rename>());
    }

    private static PatchBody Patch(string json) => new(JsonDocument.Parse(json).RootElement.Clone());
}
