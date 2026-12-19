using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Project;

/// <summary>
/// What a project gate answered — the Java <c>GateResult</c>. <see cref="Unreachable"/> is the bodiless 404 (absent, another
/// company's, or not visible to the caller, alike: §6t); <see cref="Denied"/> the 403 of a caller who can see the project.
/// </summary>
internal abstract record GateResult
{
    private GateResult()
    {
    }

    public sealed record Allowed(ProjectEntity Project) : GateResult;

    public sealed record Denied : GateResult;

    public sealed record Unreachable : GateResult;
}
