using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Project;

/// <summary>What a write to a project itself came to — the Java create, archive and colour services' <c>Outcome</c>s.</summary>
internal abstract record ProjectWrite
{
    private ProjectWrite()
    {
    }

    /// <summary>Absent, another company's, or not visible to the caller — a bodiless 404.</summary>
    public sealed record NotFound : ProjectWrite;

    public sealed record Forbidden : ProjectWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ProjectWrite;

    public sealed record Created(ProjectView View) : ProjectWrite;

    public sealed record Updated(ProjectView View) : ProjectWrite;
}
