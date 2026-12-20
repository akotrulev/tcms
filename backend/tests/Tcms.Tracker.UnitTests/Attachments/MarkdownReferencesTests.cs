using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

[TestFixture]
public sealed class MarkdownReferencesTests
{
    private const string First = "0193c000-0000-7000-8000-000000000001";
    private const string Second = "0193c000-0000-7000-8000-000000000002";

    [Test]
    public void Should_NameEveryFileOnceInTheOrderFirstNamed_When_ATextNamesThem()
    {
        var text = $"![a](attachment:{Second}) then [log](attachment:{First}) and attachment:{Second} again";

        var named = MarkdownReferences.In(text);

        Assert.That(named, Is.EqualTo(new[] { Guid.Parse(Second), Guid.Parse(First) }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("No file here.")]
    [TestCase("attachment:not-an-id")]
    [TestCase("attachment:0193C000-0000-7000-8000-000000000001")]
    [TestCase("attachment:0193c00000007000800000000000001")]
    [TestCase("file:0193c000-0000-7000-8000-000000000001")]
    public void Should_NameNothing_When_TheTextHoldsNoReference(string? text) =>
        Assert.That(MarkdownReferences.In(text), Is.Empty);
}
