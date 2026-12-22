using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Project;

/// <summary>What a write to a project itself came to — the Java create, archive and colour services' <c>Outcome</c>s.</summary>
public abstract record ProjectWrite
{
    private ProjectWrite()
    {
    }

    /// <summary>Absent, another company's, or not visible to the caller — a bodiless 404.</summary>
    public sealed record NotFound : ProjectWrite;

    public sealed record Forbidden : ProjectWrite;

    /// <summary>The body names a client and the company has Clients switched off.</summary>
    public sealed record ClientsOff : ProjectWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ProjectWrite;

    public sealed record Created(ProjectView View) : ProjectWrite;

    public sealed record Updated(ProjectView View) : ProjectWrite;
}
