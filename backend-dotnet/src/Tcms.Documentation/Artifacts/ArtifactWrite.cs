using ArtifactView = Tcms.Http.Contract.Artifact;

namespace Tcms.Documentation.Artifacts;

/// <summary>What an artifact write came to — the Java <c>ArtifactWriteService.Outcome</c>.</summary>
internal abstract record ArtifactWrite : IWriteOutcome
{
    private ArtifactWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : ArtifactWrite;

    internal sealed record Forbidden : ArtifactWrite;

    /// <summary>The key is held, and not for the scope asked for or the row's scope.</summary>
    internal sealed record ForbiddenAtScope : ArtifactWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ArtifactWrite;

    /// <summary>The row changed between the read and the save.</summary>
    internal sealed record Stale : ArtifactWrite;

    internal sealed record Created(ArtifactView View) : ArtifactWrite;

    /// <summary>The key had already registered an artifact: that one as it now stands, and nothing was written.</summary>
    internal sealed record Replayed(ArtifactView View) : ArtifactWrite;

    internal sealed record Updated(ArtifactView View) : ArtifactWrite;

    /// <summary>The row's state refuses the change; <paramref name="Message"/> names the way forward.</summary>
    internal sealed record Unchangeable(string Message) : ArtifactWrite;

    /// <summary>The register keeps this row; <paramref name="Message"/> says why.</summary>
    internal sealed record Undeletable(string Message) : ArtifactWrite;

    internal sealed record Deleted : ArtifactWrite;
}
