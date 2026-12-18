using Tcms.Execution.Plans;

namespace Tcms.Execution.UnitTests.Plans;

[TestFixture]
public sealed class PlanCriteriaTests
{
    [Test]
    public void Should_ReadBackWhatItStored_When_ACriterionHasALabel()
    {
        var stored = PlanCriteria.Serialize([new CriterionBody("pass_rate", ">=", 90, "Nine in ten")]);

        var parsed = PlanCriteria.Parse(stored);

        Assert.That(parsed, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(parsed[0].Metric, Is.EqualTo("pass_rate"));
            Assert.That(parsed[0].Op, Is.EqualTo(">="));
            Assert.That(parsed[0].Value, Is.EqualTo(90));
            Assert.That(parsed[0].Label, Is.EqualTo("Nine in ten"));
            Assert.That(parsed[0].Met, Is.Null);
            Assert.That(parsed[0].Actual, Is.Null);
        });
    }

    [TestCase("90", "coverage >= 90.0")]
    [TestCase("99.5", "coverage >= 99.5")]
    [TestCase("0", "coverage >= 0.0")]
    [TestCase("10000000", "coverage >= 1.0E7")]
    [TestCase("0.0001", "coverage >= 1.0E-4")]
    [TestCase("\"oops\"", "coverage >= 0.0")]
    public void Should_LabelAsTheJavaDid_When_NoLabelIsStored(string value, string label)
    {
        var parsed = PlanCriteria.Parse($$"""[{"metric":"coverage","op":">=","value":{{value}}}]""");

        Assert.That(parsed[0].Label, Is.EqualTo(label));
    }

    [TestCase(null)]
    [TestCase("  ")]
    [TestCase("{}")]
    [TestCase("[1,{\"op\":\">\"},{\"metric\":\"coverage\",\"op\":null}]")]
    public void Should_ServeNone_When_TheColumnHoldsNoCriterion(string? stored) =>
        Assert.That(PlanCriteria.Parse(stored), Is.Empty);

    [Test]
    public void Should_StoreNothing_When_NoListWasSent() =>
        Assert.That(PlanCriteria.Serialize(null), Is.Null);

    [TestCase(">=", true)]
    [TestCase("==", true)]
    [TestCase("<>", true)]
    [TestCase("=>", false)]
    [TestCase(null, false)]
    public void Should_KnowTheOperators_When_Asked(string? op, bool known) =>
        Assert.That(PlanCriteria.IsKnownOperator(op), Is.EqualTo(known));

    [Test]
    public void Should_ReadAttributesAsText_When_TheyAreNotAllStrings()
    {
        var attributes = PlanCriteria.Attributes("""{"browser":"firefox","cores":8,"headless":true,"gone":null,"nested":{"a":1}}""");

        Assert.That(attributes, Is.EquivalentTo(new Dictionary<string, string>
        {
            ["browser"] = "firefox",
            ["cores"] = "8",
            ["headless"] = "true",
            ["nested"] = string.Empty,
        }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("[]")]
    public void Should_HaveNoAttributes_When_TheColumnHoldsNoObject(string? stored) =>
        Assert.That(PlanCriteria.Attributes(stored), Is.Empty);
}
