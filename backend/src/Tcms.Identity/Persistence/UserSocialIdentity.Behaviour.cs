namespace Tcms.Identity.Persistence;

public sealed partial class UserSocialIdentity
{
    /// <summary>The provider as stored: the upper-case name (<c>ck_user_social_identity_provider</c>).</summary>
    public static string StoredName(SocialProviderKey provider) => provider.ToString().ToUpperInvariant();

    public static UserSocialIdentity Link(
        Guid id, Guid userId, SocialProviderKey provider, string subject, string? emailAtLink, DateTimeOffset now) =>
        new()
        {
            Id = id,
            UserId = userId,
            Provider = StoredName(provider),
            Subject = subject,
            EmailAtLink = emailAtLink,
            LinkedAt = now.UtcDateTime,
        };

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now.UtcDateTime;
}
