using System.Text.Json;
using NSubstitute;
using Tcms.Http;

namespace Tcms.Reporting.UnitTests;

/// <summary>What a saved report may be, and what is stored for its parameters.</summary>
[TestFixture]
public sealed class ReportDefinitionRulesTests
{
    [Test]
    public void Should_RefuseNothing_When_TheTypeIsKnownAndTheNameGiven()
    {
        var errors = Refusals("""{"type":"run_summary","name":"Cycle","parameters":{"runId":"x"}}""");

        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void Should_CollectBothFields_When_TheTypeIsUnknownAndTheNameBlank()
    {
        var errors = Refusals("""{"type":"trend","name":"   "}""");

        Assert.Multiple(() =>
        {
            Assert.That(errors.Keys, Is.EqualTo(new[] { "type", "name" }));
            Assert.That(errors["type"], Is.EqualTo(new[] { "This server has no report called 'trend'. It can produce: run_summary." }));
            Assert.That(errors["name"], Is.EqualTo(new[] { "Give this saved report a name." }));
        });
    }

    [TestCase("\"runId\"", "STRING")]
    [TestCase("[]", "ARRAY")]
    [TestCase("null", "NULL")]
    public void Should_RefuseTheParameters_When_TheyAreSentAndAreNotAnObject(string sent, string kind)
    {
        var errors = Refusals($$"""{"type":"run_summary","name":"Odd","parameters":{{sent}}}""");

        Assert.That(errors["parameters"], Is.EqualTo(new[] { $"Report parameters must be a JSON object, not {kind}" }));
    }

    [Test]
    public void Should_StoreAnEmptyObject_When_NoParametersAreSent()
    {
        var body = Read("""{"type":"run_summary","name":"Everything"}""");

        Assert.That(ReportDefinitionRules.ParametersText(body), Is.EqualTo("{}"));
    }

    [Test]
    public void Should_StoreWhatWasSent_When_ParametersAreAnObject()
    {
        var body = Read("""{"type":"run_summary","name":"Cycle","parameters":{"runId":"x"}}""");

        Assert.That(ReportDefinitionRules.ParametersText(body), Is.EqualTo("""{"runId":"x"}"""));
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Refusals(string json)
    {
        var computation = Substitute.For<IReportComputation>();
        computation.Type.Returns("run_summary");
        return ReportDefinitionRules.Refusals(new ReportTypes(new ReportComputations([computation])), Read(json));
    }

    // Read as the endpoint reads it: an absent member and a sent null must not come out the same.
    private static ReportDefinitionBody Read(string json) =>
        JsonSerializer.Deserialize<ReportDefinitionBody>(json, TcmsJson.Options)
        ?? throw new AssertionException("The body is an object.");
}
