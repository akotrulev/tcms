namespace Tcms.Identity;

/// <summary>What the admin surface may show about a member: whether they read the company, and which projects they see.</summary>
public sealed record AdminReach(bool ReadsCompany, IReadOnlyList<Guid> VisibleProjects);
