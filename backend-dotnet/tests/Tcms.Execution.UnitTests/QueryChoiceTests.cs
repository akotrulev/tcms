using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests;

[TestFixture]
public sealed class QueryChoiceTests
{
    [TestCase(null, AggregationPolicy.LATEST)]
    [TestCase("  ", AggregationPolicy.LATEST)]
    [TestCase(" worst ", AggregationPolicy.WORST)]
    [TestCase("Latest_Per_Config", AggregationPolicy.LATEST_PER_CONFIG)]
    public void Should_ReadTheValue_When_ItNamesAMemberOrIsBlank(string? value, AggregationPolicy expected)
    {
        var parsed = QueryChoice.TryParse(value, AggregationPolicy.LATEST, out var choice);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(choice, Is.EqualTo(expected));
        });
    }

    [TestCase("AVERAGE")]
    [TestCase("2")]
    [TestCase("LATEST,WORST")]
    public void Should_Refuse_When_TheValueNamesNoMember(string value) =>
        Assert.That(QueryChoice.TryParse(value, AggregationPolicy.LATEST, out _), Is.False);
}
