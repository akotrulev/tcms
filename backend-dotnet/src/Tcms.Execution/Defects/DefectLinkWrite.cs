using DefectLinkView = Tcms.Http.Contract.DefectLink;

namespace Tcms.Execution.Defects;

/// <summary>What a write of a defect link came to — the Java <c>DefectLinkService.Outcome</c>.</summary>
public abstract record DefectLinkWrite
{
    private DefectLinkWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : DefectLinkWrite;

    public sealed record Forbidden : DefectLinkWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DefectLinkWrite;

    public sealed record RunClosed : DefectLinkWrite;

    /// <summary><paramref name="Created"/> is false when this exact defect was already linked.</summary>
    public sealed record Linked(DefectLinkView View, bool Created) : DefectLinkWrite;

    public sealed record Unlinked : DefectLinkWrite;
}
