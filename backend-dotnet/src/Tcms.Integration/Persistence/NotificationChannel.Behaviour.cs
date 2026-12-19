namespace Tcms.Integration.Persistence;

/// <summary>The Java <c>NotificationChannel</c>'s mutators. An edit bumps <c>LockVersion</c> once: there is no <c>@Version</c> to do it.</summary>
public sealed partial class NotificationChannel
{
    internal static NotificationChannel Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string kind,
        string name,
        bool enabled,
        string config,
        byte[]? secret,
        string? secretHint,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Kind = kind,
            Name = name,
            Enabled = enabled,
            Config = config,
            Secret = secret,
            SecretHint = secretHint,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>Everything an edit may change but the credential. The kind is fixed at creation.</summary>
    internal void Apply(string name, bool enabled, string config, DateTimeOffset now)
    {
        Name = name;
        Enabled = enabled;
        Config = config;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>Called only when an edit sends one, beside <see cref="Apply"/>: an edit form has no secret to send back.</summary>
    internal void ReplaceSecret(byte[] secret, string? secretHint)
    {
        Secret = secret;
        SecretHint = secretHint;
    }
}
