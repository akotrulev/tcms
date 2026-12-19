using ArtifactView = Tcms.Http.Contract.Artifact;

namespace Tcms.Documentation.Artifacts;

/// <summary>What a register read came to.</summary>
internal abstract record ArtifactRead
{
    private ArtifactRead()
    {
    }

    internal sealed record NotFound : ArtifactRead;

    /// <summary>The scope and the plan asked for do not agree.</summary>
    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ArtifactRead;

    internal sealed record Register(IReadOnlyList<ArtifactView> Rows) : ArtifactRead;
}
