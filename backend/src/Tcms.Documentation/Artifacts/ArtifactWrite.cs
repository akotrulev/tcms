using ArtifactView = Tcms.Http.Contract.Artifact;

namespace Tcms.Documentation.Artifacts;

/// <summary>What an artifact write came to — the Java <c>ArtifactWriteService.Outcome</c>.</summary>
public abstract record ArtifactWrite : IWriteOutcome
{
    private ArtifactWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : ArtifactWrite;

    public sealed record Forbidden : ArtifactWrite;

    /// <summary>The key is held, and not for the scope asked for or the row's scope.</summary>
    public sealed record ForbiddenAtScope : ArtifactWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ArtifactWrite;

    /// <summary>The row changed between the read and the save.</summary>
    public sealed record Stale : ArtifactWrite;

    public sealed record Created(ArtifactView View) : ArtifactWrite;

    /// <summary>The key had already registered an artifact: that one as it now stands, and nothing was written.</summary>
    public sealed record Replayed(ArtifactView View) : ArtifactWrite;

    public sealed record Updated(ArtifactView View) : ArtifactWrite;

    /// <summary>The row's state refuses the change; <paramref name="Message"/> names the way forward.</summary>
    public sealed record Unchangeable(string Message) : ArtifactWrite;

    /// <summary>The register keeps this row; <paramref name="Message"/> says why.</summary>
    public sealed record Undeletable(string Message) : ArtifactWrite;

    public sealed record Deleted : ArtifactWrite;
}
