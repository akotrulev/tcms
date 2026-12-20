namespace Tcms.Integration.Persistence;

/// <summary>The Java <c>TrackerIdentity</c>'s mutators. Each bumps <c>LockVersion</c> once.</summary>
public sealed partial class TrackerIdentity
{
    private const string PersonalAccessToken = "PAT";

    internal static TrackerIdentity Connect(
        Guid id,
        Guid companyId,
        Guid userId,
        string provider,
        string baseUrl,
        byte[] secret,
        string? secretHint,
        string? accountId,
        DateTimeOffset? expiresAt,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            UserId = userId,
            Provider = provider,
            BaseUrl = baseUrl,
            AuthMethod = PersonalAccessToken,
            Secret = secret,
            SecretHint = secretHint,
            AccountId = accountId,
            ExpiresAt = expiresAt?.UtcDateTime,
            Enabled = true,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>A new token clears what was known about the old one.</summary>
    internal void Rotate(byte[] secret, string? secretHint, string? accountId, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        Secret = secret;
        SecretHint = secretHint;
        AccountId = accountId;
        ExpiresAt = expiresAt?.UtcDateTime;
        LastError = null;
        LastCheckedAt = null;
        Enabled = true;
        Touch(now);
    }

    internal void RecordCheck(string? error, DateTimeOffset now)
    {
        LastError = error;
        LastCheckedAt = now.UtcDateTime;
        Touch(now);
    }

    /// <summary>Disabled, failing or past its expiry — the one rule <c>connected-members</c> states.</summary>
    internal static bool NeedsAttention(bool enabled, string? lastError, DateTime? expiresAt, DateTimeOffset now) =>
        !enabled || lastError is not null || expiresAt <= now.UtcDateTime;

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
