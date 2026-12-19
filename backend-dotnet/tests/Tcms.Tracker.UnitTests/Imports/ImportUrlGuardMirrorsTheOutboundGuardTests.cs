namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>
/// Ports the Java <c>ImportUrlGuardMirrorsTheOutboundGuardTest</c> (plan 030 D5): a copy of a security control that may drift is
/// worse than no copy.
/// </summary>
[TestFixture]
public sealed class ImportUrlGuardMirrorsTheOutboundGuardTests
{
    private const string Begin = "// ---- BEGIN MIRRORED SOURCE ----";

    private const string End = "// ---- END MIRRORED SOURCE ----";

    private static string[] Lines(string module, string file) =>
        File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "repo", module, file)).Split('\n');

    private static string[] Outbound => Lines("Tcms.Integration", "OutboundUrlGuard.cs");

    private static string[] Imports => Lines("Tcms.Tracker", "ImportUrlGuard.cs");

    private static string[] Region(string[] lines)
    {
        var from = Array.FindIndex(lines, line => line.Contains(Begin, StringComparison.Ordinal));
        var to = Array.FindIndex(lines, line => line.Contains(End, StringComparison.Ordinal));
        Assert.That((from >= 0, to > from), Is.EqualTo((true, true)), "a removed marker is a removed check");
        return lines[(from + 1)..to];
    }

    [Test]
    public void Should_BeByteIdentical_When_TheTwoMarkedRegionsAreRead() =>
        Assert.That(string.Join('\n', Region(Imports)), Is.EqualTo(string.Join('\n', Region(Outbound))));

    [Test]
    public void Should_HoldTheRules_When_TheRegionIsRead()
    {
        var region = Region(Imports);

        Assert.Multiple(() =>
        {
            Assert.That(region, Has.Length.EqualTo(79));
            Assert.That(string.Join('\n', region), Does.Contain("IsPrivate").And.Contain("IsIPv6LinkLocal"));
        });
    }

    /// <summary>The one rule that sits above the markers: which characters make an address unreadable.</summary>
    [Test]
    public void Should_RefuseTheSameCharacters_When_TheDeclarationAboveTheRegionIsRead()
    {
        static string Declared(string[] lines) =>
            lines.Single(line => line.Contains("SearchValues<char> Illegal", StringComparison.Ordinal));

        Assert.That(Declared(Imports), Is.EqualTo(Declared(Outbound)));
    }
}
