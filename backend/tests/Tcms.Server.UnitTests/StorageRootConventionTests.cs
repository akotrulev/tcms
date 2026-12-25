using Tcms.Storage;

namespace Tcms.Server.UnitTests;

/// <summary>
/// Every blob root the server writes to by default, asked of each thing that has to provide the directory (the Java
/// <c>ConfigConventionTest</c>'s storage-root rules): the image creates it, the local stack's volume holds it, and production bind-mounts
/// it at the same path. A root that one of them misses fails its first write, or loses its bytes on the next <c>up</c>.
/// </summary>
[TestFixture]
public sealed class StorageRootConventionTests
{
    private const string LocalVolume = "/var/lib/tcms";

    private static IEnumerable<string> Roots =>
        typeof(StorageOptions).GetProperties()
            .Where(property => property.PropertyType == typeof(StorageRootOptions))
            .Select(property => ((StorageRootOptions)property.GetValue(new StorageOptions())!).Root);

    [Test]
    public void Should_SeeAllThreeStores_When_TheRootsAreRead() => Assert.That(Roots.Count(), Is.EqualTo(3));

    [TestCaseSource(nameof(Roots))]
    public void Should_BeCreatedInTheImage_When_ItIsADefaultRoot(string root) =>
        Assert.That(CodeOf("Dockerfile"), Does.Contain(root));

    [TestCaseSource(nameof(Roots))]
    public void Should_LiveUnderTheLocalStacksVolume_When_ItIsADefaultRoot(string root) =>
        Assert.Multiple(() =>
        {
            Assert.That(CodeOf("compose.yaml"), Does.Contain($":{LocalVolume}\n"));
            Assert.That(root, Does.StartWith($"{LocalVolume}/"));
        });

    [TestCaseSource(nameof(Roots))]
    [Ignore("deploy/compose.prod.yaml is not part of the public copy of this repository")]
    public void Should_BeBindMountedInProduction_When_ItIsADefaultRoot(string root) =>
        Assert.That(CodeOf("compose.prod.yaml"), Does.Contain($"- {root}:{root}\n"));

    /// <summary>The file without its comment lines, which name the very paths the rules look for.</summary>
    private static string CodeOf(string name) =>
        string.Concat(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "repo", name))
            .Where(line => !line.TrimStart().StartsWith('#'))
            .Select(line => line + "\n"));
}
