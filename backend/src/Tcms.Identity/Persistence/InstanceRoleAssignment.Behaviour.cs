namespace Tcms.Identity.Persistence;

/// <summary>The Java <c>InstanceRoleAssignment</c>'s factory: a SYSTEM grant, to a person and never to a team.</summary>
public sealed partial class InstanceRoleAssignment
{
    public static InstanceRoleAssignment ForUser(Guid id, Guid roleId, Guid userId, Guid? grantedBy, DateTimeOffset now) =>
        new()
        {
            Id = id,
            RoleId = roleId,
            UserId = userId,
            GrantedBy = grantedBy,
            GrantedAt = now.UtcDateTime,
        };
}
