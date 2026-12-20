namespace Tcms.Identity;

/// <summary>
/// How far one caller's administrative sight and reach extend in the company open — the Java <c>AdminReach</c>, asked once
/// per request (<see cref="IAdminDirectory.ReachOfAsync"/>) and then consulted per row.
/// </summary>
/// <param name="VisibleProjects">Projects the caller holds <c>project:read</c> on, by name: only these projects' names may
/// appear in a response.</param>
/// <param name="StaffableProjects">Projects the caller holds <c>project:members</c> on — exactly the PROJECT-scope grants they
/// may create and revoke. Deliberately not the same set: a Member sees and may not staff.</param>
/// <param name="CompanyWide"><c>company:members</c>: grant and revoke company-wide, invite and remove people.</param>
/// <param name="ManageTeams"><c>company:teams</c>, its own term for the reason the Java states: folded into
/// <paramref name="CompanyWide"/>, a future role holding <c>company:members</c> alone would edit the org chart.</param>
/// <param name="IssueTokens"><c>token:issue</c>, its own term for the same reason.</param>
/// <param name="ManageIdentityProviders"><c>company:idp</c>, its own term for the same reason.</param>
/// <param name="ReadsCompany"><c>company:read</c> asked at COMPANY scope, never "held on any project".</param>
public sealed record AdminReach(
    IReadOnlyList<Guid> VisibleProjects,
    IReadOnlyList<Guid> StaffableProjects,
    bool CompanyWide,
    bool ManageTeams,
    bool IssueTokens,
    bool ManageIdentityProviders,
    bool ReadsCompany)
{
    /// <summary>
    /// May this caller grant and revoke on <paramref name="projectId"/> — null meaning company-wide? The one place the
    /// scope-dependent gate is decided, so the list filter, the grant and the revoke cannot disagree. The project branch
    /// asks <see cref="StaffableProjects"/> only, never "or company-wide".
    /// </summary>
    public bool MayStaff(Guid? projectId) => projectId is { } project ? StaffableProjects.Contains(project) : CompanyWide;

    /// <summary>
    /// May this caller see the grants of <paramref name="projectId"/> (plan 034): a project's by anyone who reads that
    /// project, the company-wide ones by anyone on at least one project, and by whoever may grant them.
    /// </summary>
    public bool MayReadGrant(Guid? projectId) =>
        projectId is { } project ? VisibleProjects.Contains(project) : CompanyWide || VisibleProjects.Count > 0;

    /// <summary>Whether a project's <em>name</em> may be put on the wire for this caller.</summary>
    public bool MaySee(Guid? projectId) => projectId is { } project && VisibleProjects.Contains(project);
}
