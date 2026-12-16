namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class AutomationKeysTests
{
    [Test]
    public void Should_JoinFeatureAndScenarioVerbatim_When_Cucumber()
    {
        Assert.That(AutomationKeys.Cucumber("Orders", "Cancel an order"), Is.EqualTo("Orders#Cancel an order"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_BeTheTestAlone_When_ThereIsNoOwner(string? owner)
    {
        Assert.That(AutomationKeys.Join(owner, "cancelsAnOrder"), Is.EqualTo("cancelsAnOrder"));
    }
}
