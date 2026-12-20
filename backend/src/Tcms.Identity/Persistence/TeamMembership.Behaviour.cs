namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>TeamMembership</c>'s factory and its one mutator. A lead is a member with a flag: it confers nothing, and
/// promoting someone keeps the one fact the row carries, when they joined.
/// </summary>
public sealed partial class TeamMembership
{
    public static TeamMembership Join(Guid companyId, Guid teamId, Guid userId, bool lead, DateTimeOffset now) =>
        new()
        {
            CompanyId = companyId,
            TeamId = teamId,
            UserId = userId,
            IsLead = lead,
            JoinedAt = now.UtcDateTime,
        };

    public void SetLead(bool lead) => IsLead = lead;
}
