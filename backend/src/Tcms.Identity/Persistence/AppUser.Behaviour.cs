namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>AppUser</c>'s factories and transitions. Every change bumps <see cref="LockVersion"/>, as the Java
/// <c>@Version</c> did; a change to what the account may do also bumps <see cref="PermissionVersion"/>, the <c>pv</c>
/// epoch that makes every session issued before it re-authenticate.
/// </summary>
public sealed partial class AppUser
{
    /// <summary>The Java <c>isActive()</c>: only an ACTIVE account holds any permission.</summary>
    public bool IsActive => Status == UserStatus.Active;

    /// <summary>An account that exists before anyone has signed in to it: INVITED, no password, <c>en</c> and UTC.</summary>
    public static AppUser Invite(Guid id, string email, string canonicalName, DateTimeOffset now) =>
        new()
        {
            Id = id,
            Email = email,
            CanonicalName = canonicalName,
            Status = UserStatus.Invited,
            Locale = "en",
            Timezone = "UTC",
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>An account an identity provider vouched for: ACTIVE at once, with no password.</summary>
    public static AppUser Federate(Guid id, string email, string canonicalName, DateTimeOffset now)
    {
        var user = Invite(id, email, canonicalName, now);
        user.Status = UserStatus.Active;
        return user;
    }

    /// <summary>An invitation accepted: ACTIVE with <paramref name="passwordHash"/>, and every earlier session revoked.</summary>
    public void Activate(string? passwordHash, DateTimeOffset now)
    {
        Status = UserStatus.Active;
        PasswordHash = passwordHash;
        Touch(now);
        RevokeSessions();
    }

    /// <summary>The off switch: DEACTIVATED holds nothing anywhere, Instance Admin included, and every session ends.</summary>
    public void Deactivate(DateTimeOffset now)
    {
        Status = UserStatus.Deactivated;
        Touch(now);
        RevokeSessions();
    }

    /// <summary>Bumps the <c>pv</c> epoch: a session token carrying an older value is refused on its next request.</summary>
    public void RevokeSessions()
    {
        PermissionVersion++;
        LockVersion++;
    }

    public void ChangePassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        Touch(now);
    }

    public void RecordLogin(DateTimeOffset now)
    {
        LastLoginAt = now.UtcDateTime;
        LockVersion++;
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
