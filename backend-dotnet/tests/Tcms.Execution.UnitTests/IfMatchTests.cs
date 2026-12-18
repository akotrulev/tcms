namespace Tcms.Execution.UnitTests;

[TestFixture]
public sealed class IfMatchTests
{
    [TestCase(null, null)]
    [TestCase("  ", null)]
    [TestCase("4", 4L)]
    [TestCase(" \"7\" ", 7L)]
    [TestCase("-1", -1L)]
    public void Should_ReadTheVersion_When_TheHeaderIsAbsentOrANumber(string? header, long? version)
    {
        var read = IfMatch.TryParse(header, out var parsed);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(parsed, Is.EqualTo(version));
        });
    }

    [TestCase("not-a-number")]
    [TestCase("W/\"7\"")]
    [TestCase("\"")]
    public void Should_Refuse_When_TheHeaderIsNotAVersion(string header) => Assert.That(IfMatch.TryParse(header, out _), Is.False);
}
