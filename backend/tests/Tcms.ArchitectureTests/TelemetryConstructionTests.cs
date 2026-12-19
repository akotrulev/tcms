using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Plan 026 §4, O2: a module's <c>ActivitySource</c> and <c>Meter</c> come from <c>TcmsTelemetry.For</c>, so each is named
/// <c>Tcms.&lt;Module&gt;</c>, created once, and caught by the host's <c>Tcms.*</c> subscription. One created anywhere
/// else is a source nobody exports, or a second one per call.
/// </summary>
[TestFixture]
public sealed partial class TelemetryConstructionTests
{
    private const string Factory = "src/Tcms.Http/Telemetry/TcmsTelemetry.cs";

    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [Test]
    public void Should_CreateNoSourceOrMeter_When_TheFileIsNotTcmsTelemetry()
    {
        var offenders = SourceFiles()
            .Where(path => !string.Equals(Relative(path), Factory, StringComparison.Ordinal))
            .Where(path => Construction().IsMatch(File.ReadAllText(path)))
            .Select(Relative);

        Assert.That(offenders, Is.Empty);
    }

    [Test]
    public void Should_CreateTheSourceAndTheMeter_When_TheFileIsTcmsTelemetry()
    {
        var text = File.ReadAllText(Path.Combine(Root, Factory));

        Assert.That(Construction().Matches(text).Select(match => match.Groups["type"].Value).Distinct(), Is.EquivalentTo(new[] { "ActivitySource", "Meter" }),
            "the rule must still see what it forbids, or it passes over nothing");
    }

    [TestCase("private static readonly ActivitySource Source = new(\"Tcms.X\");")]
    [TestCase("var meter = new System.Diagnostics.Metrics.Meter(\"x\");")]
    [TestCase("Meter meter = new (\"x\");")]
    [TestCase("return new ActivitySource (name);")]
    public void Should_SeeAConstruction_When_ItIsSpelledAnyWay(string code) =>
        Assert.That(Construction().IsMatch(code), Is.True);

    [TestCase("TcmsTelemetry.For(\"Tenancy\").Meter.CreateCounter<long>(\"x\");")]
    [TestCase("services.AddMetrics(); // IMeterFactory")]
    public void Should_SeeNoConstruction_When_TheCodeOnlyUsesOne(string code) =>
        Assert.That(Construction().IsMatch(code), Is.False);

    private static IEnumerable<string> SourceFiles() =>
        new[] { "src", "tools" }
            .Select(folder => Path.Combine(Root, folder))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
            .Where(path => !Relative(path).Split('/').Any(segment => segment is "obj" or "bin"));

    private static string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary><c>new [System.Diagnostics.[Metrics.]]ActivitySource|Meter(</c>, or a target-typed <c>new(</c> assigned to one.</summary>
    [GeneratedRegex(
        @"new\s+(?:System\.Diagnostics\.(?:Metrics\.)?)?(?<type>ActivitySource|Meter)\s*\(|\b(?<type>ActivitySource|Meter)\s+\w+\s*=\s*new\s*\(",
        RegexOptions.ExplicitCapture)]
    private static partial Regex Construction();
}
