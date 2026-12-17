namespace Tcms.Identity.Persistence;

public sealed partial class UserIdentity
{
    /// <summary>Binds an issuer's subject to an account in the provider's company, signed in now.</summary>
    public static UserIdentity Link(
        Guid id, Guid companyId, Guid userId, Guid providerId, string subject, string? emailAtLink, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            UserId = userId,
            ProviderId = providerId,
            Subject = subject,
            EmailAtLink = emailAtLink,
            LinkedAt = now.UtcDateTime,
            LastLoginAt = now.UtcDateTime,
        };

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now.UtcDateTime;
}
