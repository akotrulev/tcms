using Contract = Tcms.Http.Contract;

namespace Tcms.Reporting.UnitTests;

/// <summary>The selection as predicates, their parameters and the lines the report prints about them.</summary>
[TestFixture]
public sealed class AggregateSelectionTests
{
    private const string Id = "00000000-0000-7000-8000-000000000001";

    private const string Everything = $$"""
        {"policy":" worst ","planIds":["{{Id}}"],"configurationIds":["{{Id}}"],"featureIds":["{{Id}}"],
         "suitePaths":["s1","s2"],"automationStatuses":["MANUAL","AUTOMATED"],"sources":["INGESTED"],
         "from":"2026-03-01T00:00:00Z","to":"2026-04-01T00:00:00Z"}
        """;

    private static AggregateSelection Of(string json) => AggregateSelection.Parse(ReportParameters.Parse(json));

    [Test]
    public void Should_HoldTheSamePolicyNamesAsThePlanPage_When_Compared() =>
        Assert.That(Enum.GetNames<AggregationPolicy>(), Is.EquivalentTo(Enum.GetNames<Contract.AggregationPolicy>()));

    [Test]
    public void Should_NarrowOnNothingUnderLatest_When_NothingIsSent()
    {
        var selection = Of("{}");

        Assert.Multiple(() =>
        {
            Assert.That(selection.Policy, Is.EqualTo(AggregationPolicy.LATEST));
            Assert.That(selection.IsWholeProject, Is.True);
            Assert.That(selection.Where(), Is.Empty);
            Assert.That(selection.Parameters(), Is.Empty);
            Assert.That(selection.Applied(), Is.EqualTo(new ReportModel.Entry[]
            {
                new("Aggregation policy", "LATEST"), new("Selection", "Every recorded execution in this project"),
            }));
        });
    }

    [Test]
    public void Should_BindEveryNameItWrites_When_EveryFacetIsSent()
    {
        var selection = Of(Everything);

        var sql = selection.Where();
        var names = selection.Parameters().Select(parameter => parameter.ParameterName).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(selection.Policy, Is.EqualTo(AggregationPolicy.WORST));
            Assert.That(selection.IsWholeProject, Is.False);
            Assert.That(names, Is.EquivalentTo(new[]
            {
                "planIds", "configurationIds", "featureIds", "automationStatuses", "sources", "suitePath0", "suitePath1",
                "from", "to",
            }));
            Assert.That(names, Has.All.Matches<string>(name => sql.Contains($"@{name}", StringComparison.Ordinal)));
            Assert.That(sql, Does.Contain("AND (f.suite_path <@ CAST(@suitePath0 AS ltree) OR f.suite_path <@ CAST(@suitePath1 AS ltree))"));
            Assert.That(sql, Does.Contain("f.executed_at >= @from").And.Contain("f.executed_at < @to"));
        });
    }

    [Test]
    public void Should_SayWhatItNarrowedOn_When_EveryFacetIsSent() =>
        Assert.That(Of(Everything).Applied(), Is.EqualTo(new ReportModel.Entry[]
        {
            new("Aggregation policy", "WORST"),
            new("Plans", "1 selected"),
            new("Configurations", "1 selected"),
            new("Features", "1 selected"),
            new("Suites", "s1, s2"),
            new("Automation status", "MANUAL, AUTOMATED"),
            new("Source", "INGESTED"),
            new("Executed between", "2026-03-01T00:00:00Z and 2026-04-01T00:00:00Z (upper bound excluded)"),
        }));

    [TestCase("""{"from":"2026-03-01T00:00:00Z"}""", "2026-03-01T00:00:00Z and now (upper bound excluded)")]
    [TestCase("""{"to":"2026-03-01T00:00:00Z"}""", "the beginning and 2026-03-01T00:00:00Z (upper bound excluded)")]
    public void Should_NameTheOpenEnd_When_OneBoundIsSent(string json, string range) =>
        Assert.That(Of(json).Applied()[^1], Is.EqualTo(new ReportModel.Entry("Executed between", range)));

    [TestCase("NEWEST")]
    [TestCase("0")]
    public void Should_RefuseNamingEveryPolicy_When_ThePolicyIsUnknown(string policy) =>
        Assert.That(
            () => Of($$"""{"policy":"{{policy}}"}"""),
            Throws.ArgumentException.With.Message.EqualTo(
                $"'{policy}' is not an aggregation policy. Use one of: LATEST, LATEST_PER_CONFIG, WORST, ALL"));

    [Test]
    public void Should_Refuse_When_TheRangeRunsBackwards() =>
        Assert.That(
            () => Of("""{"from":"2026-06-01T00:00:00Z","to":"2026-03-01T00:00:00Z"}"""),
            Throws.ArgumentException.With.Message.EqualTo("'to' is before 'from', so the range covers nothing"));
}
