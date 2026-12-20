namespace Tcms.Documentation.Artifacts;

/// <summary>What <see cref="ArtifactRules"/> made of a registration or a correction.</summary>
internal abstract record ArtifactCheck
{
    private ArtifactCheck()
    {
    }

    internal sealed record Registration(NewArtifact Artifact) : ArtifactCheck;

    internal sealed record Correction(string Title, string Category, string? Description) : ArtifactCheck;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ArtifactCheck;
}
