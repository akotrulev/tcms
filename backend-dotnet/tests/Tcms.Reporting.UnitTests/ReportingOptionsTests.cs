using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tcms.Reporting.UnitTests;

/// <summary><c>Tcms:Reporting</c>: the Java's defaults, and its four bounds refused with its sentences.</summary>
[TestFixture]
public sealed class ReportingOptionsTests
{
    [Test]
    public void Should_HoldTheJavaDefaults_When_NothingIsConfigured()
    {
        var options = Read();

        Assert.Multiple(() =>
        {
            Assert.That(options.Enabled, Is.True);
            Assert.That(options.FailingRepeatedlyWindow, Is.EqualTo(3));
            Assert.That(options.FlakeWindow, Is.EqualTo(TimeSpan.FromDays(90)));
            Assert.That(options.FlakeMinimumTransitions, Is.EqualTo(4));
            Assert.That(options.StuckJobTimeout, Is.EqualTo(TimeSpan.FromMinutes(15)));
        });
    }

    [Test]
    public void Should_Accept_When_EveryValueSitsOnItsBound()
    {
        var options = Read(
            ("Tcms:Reporting:FailingRepeatedlyWindow", "2"),
            ("Tcms:Reporting:FlakeWindow", "00:00:01"),
            ("Tcms:Reporting:FlakeMinimumTransitions", "1"),
            ("Tcms:Reporting:StuckJobTimeout", "00:00:01"));

        Assert.That(options.FailingRepeatedlyWindow, Is.EqualTo(2));
    }

    [TestCase("FailingRepeatedlyWindow", "1", "must be at least 2 — a window of 1 makes FAILING_REPEATEDLY mean 'failed'")]
    [TestCase("FlakeWindow", "00:00:00", "must be a positive duration — a non-positive window selects no executions")]
    [TestCase("StuckJobTimeout", "-00:00:01", "must be a positive duration — a non-positive one fails every job")]
    [TestCase("FlakeMinimumTransitions", "0", "must be at least 1 — a floor of 0 gives every case that ever ran twice a score")]
    public void Should_Refuse_When_AValueIsBelowItsBound(string key, string value, string sentence) =>
        Assert.That(
            () => Read(($"Tcms:Reporting:{key}", value)),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains($"Tcms:Reporting:{key} {sentence}"));

    private static ReportingOptions Read(params (string Key, string Value)[] settings)
    {
        using var provider = ReportingServices.Build(settings);
        return provider.GetRequiredService<IOptions<ReportingOptions>>().Value;
    }
}
