using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Server.UnitTests;

/// <summary>
/// One cap on <c>Idempotency-Key</c>, declared once per service and checked rather than shared (plan 028 D5, D11). Ported from
/// <c>backend/src/test/java/com/tcms/config/IdempotencyKeyCapTest.java</c>; the Java's pinned count of declarations is the
/// per-project check here until every module is present (plan 033). A property of the source text, so no host and no database.
/// </summary>
[TestFixture]
public sealed partial class IdempotencyKeyCapTests
{
    private const int ExpectedCap = 200;

    private static DirectoryInfo Src => new(Path.Combine(CommittedSettings.Root().FullName, "src"));

    [Test]
    public void Should_DeclareTheSameCap_When_AServiceCapsTheKey()
    {
        var declared = Sources(Src).SelectMany(Declarations).ToList();

        Assert.That(declared, Is.Not.Empty, "a check over no declaration passes for the wrong reason");
        Assert.That(declared.Where(found => found.Cap != ExpectedCap), Is.Empty, "one key format must work on every part of the API");
    }

    [Test]
    public void Should_PublishTheCapTheCodeEnforces_When_TheContractDeclaresTheHeader()
    {
        var lines = File.ReadAllLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "openapi.yaml"));
        var parameter = lines
            .SkipWhile(line => line != "    IdempotencyKey:")
            .Skip(1)
            .TakeWhile(line => line.Length == 0 || line.StartsWith("      ", StringComparison.Ordinal));

        var published = parameter.Select(line => MaxLength().Match(line)).Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToList();

        Assert.That(published, Is.EqualTo(new[] { ExpectedCap }));
    }

    [Test]
    public void Should_DeclareACapPerEndpointFile_When_AProjectReadsTheHeader()
    {
        var readers = 0;
        var uncapped = new List<string>();
        foreach (var project in Src.EnumerateDirectories())
        {
            var sources = Sources(project).ToList();
            var reading = sources.Count(file =>
                file.Name.Contains("Endpoints", StringComparison.Ordinal)
                && File.ReadAllText(file.FullName).Contains("\"Idempotency-Key\"", StringComparison.Ordinal));
            var declared = sources.SelectMany(Declarations).Count();
            readers += reading;
            if (declared < reading)
            {
                uncapped.Add($"{project.Name}: {reading} endpoint files read the header, {declared} services cap it");
            }
        }

        Assert.That(readers, Is.GreaterThan(0), "no endpoint reads the header: the check no longer finds them");
        Assert.That(uncapped, Is.Empty, "an endpoint storing an uncapped key indexes whatever the caller sends");
    }

    private static IEnumerable<FileInfo> Sources(DirectoryInfo root) =>
        root.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(root.FullName, file.FullName).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"));

    private static IEnumerable<(string File, int Cap)> Declarations(FileInfo file) =>
        Declaration().Matches(File.ReadAllText(file.FullName))
            .Select(match => (file.Name, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)));

    [GeneratedRegex(@"\bconst int MaxIdempotencyKey\s*=\s*(\d+)\s*;", RegexOptions.CultureInvariant)]
    private static partial Regex Declaration();

    [GeneratedRegex(@"\bmaxLength:\s*(\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex MaxLength();
}
