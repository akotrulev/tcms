namespace Tcms.Reporting.UnitTests;

/// <summary>Which <see cref="ArgumentException"/>s a failed job may quote: the ones written for the person who asked.</summary>
[TestFixture]
public sealed class ReportRefusalTests
{
    [Test]
    public void Should_BeQuotable_When_TheParametersRefuseThemselves()
    {
        var refused = Assert.Throws<ArgumentException>(() => ReportParameters.None().RequireUuid("runId"))!;

        Assert.That(ReportRefusal.IsRefusal(refused), Is.True);
    }

    [Test]
    public void Should_NotBeQuotable_When_ALibraryThrewIt()
    {
        var thrown = Assert.Throws<ArgumentException>(() => Enum.Parse<ReportFormat>("secret-internal-name"))!;

        Assert.That(ReportRefusal.IsRefusal(thrown), Is.False);
    }

    [Test]
    public void Should_KeepTheSentenceAndTheCause_When_Built()
    {
        var cause = new FormatException("inner");

        var refusal = ReportRefusal.Because("This project has no run with that id", cause);

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Is.EqualTo("This project has no run with that id"));
            Assert.That(refusal.InnerException, Is.SameAs(cause));
        });
    }
}
