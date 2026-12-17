namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>CompanyMembership</c>'s factory and transitions. Membership is a precondition for every permission and
/// the source of none; every change bumps <see cref="LockVersion"/>, as the Java <c>@Version</c> did.
/// </summary>
public sealed partial class CompanyMembership
{
    /// <summary>Only an ACTIVE membership opens the company gate.</summary>
    public bool IsActive => Status == MembershipStatus.Active;

    public static CompanyMembership Invite(
        Guid companyId, Guid userId, string displayName, Guid? invitedBy, DateTimeOffset now) =>
        new()
        {
            CompanyId = companyId,
            UserId = userId,
            DisplayName = displayName,
            Status = MembershipStatus.Invited,
            InvitedBy = invitedBy,
            InvitedAt = now.UtcDateTime,
        };

    public void Accept(DateTimeOffset now)
    {
        Status = MembershipStatus.Active;
        AcceptedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>Offboarding: one row update, after which no stale grant confers anything.</summary>
    public void Remove()
    {
        Status = MembershipStatus.Removed;
        LockVersion++;
    }

    /// <summary>Back to INVITED under a fresh invitation; the earlier acceptance is forgotten.</summary>
    public void Reinvite(string displayName, Guid? invitedBy, DateTimeOffset now)
    {
        DisplayName = displayName;
        Status = MembershipStatus.Invited;
        InvitedBy = invitedBy;
        InvitedAt = now.UtcDateTime;
        AcceptedAt = null;
        LockVersion++;
    }

    public void Rename(string newDisplayName)
    {
        DisplayName = newDisplayName;
        LockVersion++;
    }
}
