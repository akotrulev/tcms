using DefectLinkView = Tcms.Http.Contract.DefectLink;

namespace Tcms.Execution.Defects;

/// <summary>What a write of a defect link came to — the Java <c>DefectLinkService.Outcome</c>.</summary>
internal abstract record DefectLinkWrite
{
    private DefectLinkWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : DefectLinkWrite;

    internal sealed record Forbidden : DefectLinkWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DefectLinkWrite;

    internal sealed record RunClosed : DefectLinkWrite;

    /// <summary><paramref name="Created"/> is false when this exact defect was already linked.</summary>
    internal sealed record Linked(DefectLinkView View, bool Created) : DefectLinkWrite;

    internal sealed record Unlinked : DefectLinkWrite;
}
