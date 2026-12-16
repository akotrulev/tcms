namespace Tcms.ContractGen.Tests;

[TestFixture]
public sealed class BackendRootTests
{
    private static readonly string Repo = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "repo"));
    private static readonly string Backend = Path.Combine(Repo, "backend-dotnet");
    private static readonly string Solution = Path.Combine(Backend, BackendRoot.SolutionFile);

    [Test]
    public void Should_ReturnTheStart_When_TheSolutionIsThere()
    {
        Assert.That(BackendRoot.Find(Backend, path => path == Solution), Is.EqualTo(Backend));
    }

    [Test]
    public void Should_WalkUpToTheSolution_When_StartedBelowIt()
    {
        var below = Path.Combine(Backend, "tests", "Tcms.ContractGen.Tests", "bin", "Debug", "net10.0");

        Assert.That(BackendRoot.Find(below, path => path == Solution), Is.EqualTo(Backend));
    }

    [Test]
    public void Should_StepIntoBackendDotnet_When_StartedAtTheRepositoryRoot()
    {
        Assert.That(BackendRoot.Find(Repo, path => path == Solution), Is.EqualTo(Backend));
    }

    [Test]
    public void Should_Throw_When_NoSolutionIsFound()
    {
        Assert.That(() => BackendRoot.Find(Repo, _ => false), Throws.TypeOf<DirectoryNotFoundException>());
    }
}
