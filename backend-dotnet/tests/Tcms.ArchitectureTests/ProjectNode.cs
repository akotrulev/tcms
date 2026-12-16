namespace Tcms.ArchitectureTests;

/// <summary>One project file and the projects it references, as paths relative to <c>backend-dotnet/</c>.</summary>
internal sealed record ProjectNode(string Path, IReadOnlyList<string> References)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
}
