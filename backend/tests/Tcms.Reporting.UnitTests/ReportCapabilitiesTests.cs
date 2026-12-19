using Tcms.Http.Contract;
using YamlDotNet.RepresentationModel;

namespace Tcms.Reporting.UnitTests;

/// <summary>
/// What a client is offered — the Java <c>ReportCapabilitiesTest</c>. The askable formats are a copy of the contract's
/// <c>generate</c> enum, and this is the comparison that keeps it one.
/// </summary>
[TestFixture]
public sealed class ReportCapabilitiesTests
{
    // Found by where it sits, so that a moved operation fails here instead of matching another enum of the same values.
    private static IReadOnlyList<string> GenerateFormats()
    {
        var stream = new YamlStream();
        using var reader = new StreamReader(Path.Combine(AppContext.BaseDirectory, "repo", "docs", "specs", "openapi.yaml"));
        stream.Load(reader);
        var node = stream.Documents[0].RootNode;
        foreach (var key in new[]
                 {
                     "paths", "/projects/{projectId}/reports/generate", "post", "requestBody", "content", "application/json",
                     "schema", "properties", "format", "enum",
                 })
        {
            node = ((YamlMappingNode)node)[key];
        }

        return [.. ((YamlSequenceNode)node).Select(value => ((YamlScalarNode)value).Value!)];
    }

    [Test]
    public void Should_OfferExactlyTheContractsFormats_When_EveryFormatHasARenderer()
    {
        var everything = ReportCapabilitiesView.Of(Enum.GetValues<ReportFormat>(), []);

        Assert.That(everything.Formats.Select(format => format.ToString()), Is.EquivalentTo(GenerateFormats()));
    }

    [Test]
    public void Should_OfferOnlyWhatIsInstalledAndAskable_When_Answering()
    {
        var installed = ReportCapabilitiesView.Of([ReportFormat.MD, ReportFormat.HTML, ReportFormat.JSON], []);

        Assert.That(installed.Formats, Is.EqualTo(new[] { Formats.HTML, Formats.MD }));
    }

    [Test]
    public void Should_CarryTheTypesUnfiltered_When_Answering()
    {
        var view = ReportCapabilitiesView.Of([ReportFormat.MD], ["aggregate_execution", "coverage_matrix"]);

        Assert.That(view.Types, Is.EqualTo(new[] { "aggregate_execution", "coverage_matrix" }));
    }
}
