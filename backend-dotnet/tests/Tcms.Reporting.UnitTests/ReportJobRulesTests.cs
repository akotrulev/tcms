using NSubstitute;
using DefinitionRow = Tcms.Reporting.Persistence.ReportDefinition;

namespace Tcms.Reporting.UnitTests;

/// <summary>What a report request is refused for before a job exists, in the Java <c>ReportJobService</c>'s sentences.</summary>
[TestFixture]
public sealed class ReportJobRulesTests
{
    private const string Supported = "MD, HTML, JSON";

    [TestCase("MD")]
    [TestCase("md")]
    [TestCase(" Html ")]
    [TestCase("JSON")]
    public void Should_RefuseNothing_When_TheFormatIsRenderedHere(string format)
    {
        var errors = Refusals("run_summary", format);

        Assert.That(errors, Is.Empty);
    }

    [TestCase(null, "Say which format to render. This server can produce: MD, HTML, JSON.")]
    [TestCase("  ", "Say which format to render. This server can produce: MD, HTML, JSON.")]
    [TestCase("DOCX", "This server cannot render 'DOCX'. It can produce: MD, HTML, JSON.")]
    [TestCase("1", "This server cannot render '1'. It can produce: MD, HTML, JSON.")]
    [TestCase("MD,HTML", "This server cannot render 'MD,HTML'. It can produce: MD, HTML, JSON.")]
    [TestCase("pdf", "PDF rendering is not installed on this server. It can produce: MD, HTML, JSON.")]
    [TestCase("csv", "This server cannot render CSV. It can produce: MD, HTML, JSON.")]
    public void Should_NameWhatItCanProduce_When_TheFormatIsNotRendered(string? format, string sentence)
    {
        var errors = Refusals("run_summary", format);

        Assert.That(errors["format"], Is.EqualTo(new[] { sentence }));
    }

    [TestCase(null, "Say which report this is. This server can produce: run_summary.")]
    [TestCase("trend", "This server has no report called 'trend'. It can produce: run_summary.")]
    public void Should_RefuseTheType_When_NoDefinitionSaysOne(string? type, string sentence)
    {
        var errors = Refusals(type, "MD");

        Assert.That(errors["type"], Is.EqualTo(new[] { sentence }));
    }

    [TestCase(null)]
    [TestCase("  ")]
    [TestCase(" run_summary ")]
    public void Should_TakeTheSavedType_When_TheRequestDoesNotContradictIt(string? type)
    {
        var errors = Refusals(type, "MD", definition: Saved("run_summary"), definitionId: Guid.Empty);

        Assert.That(errors, Is.Empty);
    }

    [Test]
    public void Should_RefuseTheType_When_ItContradictsTheSavedOne()
    {
        var errors = Refusals("trend", "MD", definition: Saved("run_summary"), definitionId: Guid.Empty);

        Assert.That(
            errors["type"],
            Is.EqualTo(new[] { "This saved report is a 'run_summary'. Ask for that, or leave 'type' out and let the saved report say." }));
    }

    [Test]
    public void Should_RefuseTheType_When_TheSavedOneIsNoLongerInstalled()
    {
        var errors = Refusals(null, "MD", definition: Saved("retired"), definitionId: Guid.Empty);

        Assert.That(errors["type"], Is.EqualTo(new[] { "This server has no report called 'retired'. It can produce: run_summary." }));
    }

    [Test]
    public void Should_RefuseTheDefinition_When_ItIsNotTheCallers()
    {
        var errors = Refusals("run_summary", "MD", definition: null, definitionId: Guid.Empty);

        Assert.That(errors["definitionId"], Is.EqualTo(new[] { "You have no saved report with that id in this project." }));
    }

    [TestCase("""["a"]""", "Report parameters must be a JSON object, not ARRAY")]
    [TestCase("null", "Report parameters must be a JSON object, not NULL")]
    [TestCase("{", "Report parameters are not valid JSON")]
    public void Should_RefuseTheParameters_When_TheyAreNotAnObject(string parameters, string sentence)
    {
        var errors = Refusals("run_summary", "MD", parameters);

        Assert.That(errors["parameters"], Is.EqualTo(new[] { sentence }));
    }

    [Test]
    public void Should_CollectEveryRefusalAtOnce_When_SeveralThingsAreWrong()
    {
        var errors = Refusals("trend", "PDF", "7");

        Assert.That(errors.Keys, Is.EqualTo(new[] { "type", "format", "parameters" }));
    }

    [Test]
    public void Should_ListTheSupportedFormats_When_AllThreeRenderersAreThere() =>
        Assert.That(string.Join(", ", Renderers().Supported), Is.EqualTo(Supported));

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Refusals(
        string? type, string? format, string? parameters = null, DefinitionRow? definition = null, Guid? definitionId = null)
    {
        var computation = Substitute.For<IReportComputation>();
        computation.Type.Returns("run_summary");
        return ReportJobRules.Refusals(
            new ReportTypes(new ReportComputations([computation])), Renderers(), definitionId, definition, type, format, parameters);
    }

    private static ReportRenderers Renderers() =>
        new([new HtmlReportRenderer(), new MarkdownReportRenderer(), new JsonReportRenderer()]);

    private static DefinitionRow Saved(string type) => DefinitionRow.Create(
        Guid.Empty, Guid.Empty, Guid.Empty, type, "Saved", "{}", Guid.Empty, DateTimeOffset.UnixEpoch);
}
