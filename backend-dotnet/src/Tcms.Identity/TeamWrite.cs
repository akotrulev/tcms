using TeamView = Tcms.Http.Contract.Team;

namespace Tcms.Identity;

/// <summary>What a team write came to — the Java <c>TeamWriteService.Outcome</c>.</summary>
internal abstract record TeamWrite
{
    private TeamWrite()
    {
    }

    public sealed record Forbidden : TeamWrite;

    /// <summary>The team, or the person to staff, is not in this company — one answer for absent and another company's.</summary>
    public sealed record NotFound : TeamWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : TeamWrite;

    /// <summary>Grants made through the team, or child teams, still point at it: deleting would revoke or orphan silently.</summary>
    public sealed record StillInUse(int Grants, int Children) : TeamWrite;

    public sealed record Created(TeamView View) : TeamWrite;

    public sealed record Updated(TeamView View) : TeamWrite;

    public sealed record Deleted : TeamWrite;
}
