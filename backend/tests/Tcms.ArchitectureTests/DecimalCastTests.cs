using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Plan 032 D2 and D8: in the four modules that handle money and hours, a <c>double</c> becomes a <c>decimal</c> through
/// <c>TcmsDecimal.FromDouble</c> alone. A cast keeps 15 significant digits where the Java <c>BigDecimal.valueOf</c> keeps
/// the shortest round-trip string. <c>BannedSymbols.txt</c> cannot ban it: the analyzer sees no operator method behind a
/// built-in decimal conversion, so this reads the source. Integral types convert without a cast, so no cast to
/// <c>decimal</c> is needed for one.
/// </summary>
[TestFixture]
public sealed partial class DecimalCastTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [TestCase("Tcms.Crm")]
    [TestCase("Tcms.Time")]
    [TestCase("Tcms.Staffing")]
    [TestCase("Tcms.Billing")]
    public void Should_CastNothingToDecimal_When_TheModuleIsRead(string module)
    {
        var files = SourceFiles(module).ToList();

        var casting = files
            .Where(path => Cast().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.Multiple(() =>
        {
            Assert.That(files, Is.Not.Empty, "the layout has moved and the rule would pass over nothing");
            Assert.That(casting, Is.Empty, "convert with TcmsDecimal.FromDouble");
        });
    }

    [TestCase("var hours = (decimal)input.Hours;")]
    [TestCase("return (decimal?)rate;")]
    [TestCase("Money((decimal)(a * b))")]
    [TestCase("x ?? (System.Decimal) y")]
    [TestCase("Convert.ToDecimal(value)")]
    public void Should_SeeACast_When_AValueIsConvertedToDecimal(string source) =>
        Assert.That(Cast().IsMatch(source), Is.True);

    [TestCase("typeof(decimal)")]
    [TestCase("default(decimal?)")]
    [TestCase("TcmsDecimal.FromDouble(input.Hours)")]
    [TestCase("public static decimal Sum(decimal a) => a;")]
    [TestCase("// (decimal)value would round")]
    [TestCase("/* Convert.ToDecimal(value) */")]
    public void Should_SeeNoCast_When_NothingIsConverted(string source) =>
        Assert.That(Cast().IsMatch(WithoutComments(source)), Is.False);

    private static IEnumerable<string> SourceFiles(string module)
    {
        var corpus = Path.Combine(Root, "src", module);
        return Directory.EnumerateFiles(corpus, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(corpus, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));
    }

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    [GeneratedRegex(@"(?<![\w>])\(\s*(System\.)?[Dd]ecimal\s*\??\s*\)|\bConvert\s*\.\s*ToDecimal\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex Cast();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
