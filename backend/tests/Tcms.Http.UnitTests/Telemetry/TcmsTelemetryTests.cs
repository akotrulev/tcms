using Tcms.Http.Telemetry;

namespace Tcms.Http.UnitTests.Telemetry;

[TestFixture]
public sealed class TcmsTelemetryTests
{
    [Test]
    public void Should_NameTheSourceAndTheMeterAfterTheModule_When_AModuleAsks()
    {
        var module = TcmsTelemetry.For("Probe");

        Assert.Multiple(() =>
        {
            Assert.That(module.Source.Name, Is.EqualTo("Tcms.Probe"));
            Assert.That(module.Meter.Name, Is.EqualTo("Tcms.Probe"));
        });
    }

    [Test]
    public void Should_ReturnTheSamePair_When_AModuleAsksAgain()
    {
        var first = TcmsTelemetry.For("Probe");
        var second = TcmsTelemetry.For("Probe");

        Assert.Multiple(() =>
        {
            Assert.That(second.Source, Is.SameAs(first.Source), "one source per module, never one per call");
            Assert.That(second.Meter, Is.SameAs(first.Meter));
        });
    }

    [Test]
    public void Should_GiveEachModuleItsOwnPair_When_TwoModulesAsk() =>
        Assert.That(TcmsTelemetry.For("Probe").Source, Is.Not.SameAs(TcmsTelemetry.For("Other").Source));

    [TestCase("")]
    [TestCase("tenancy")]
    [TestCase("Tcms.Tenancy")]
    [TestCase("Ten ancy")]
    public void Should_Refuse_When_TheNameIsNotAModule(string module) =>
        Assert.That(() => TcmsTelemetry.For(module), Throws.ArgumentException);
}
