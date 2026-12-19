namespace Tcms.Integration.Persistence;

/// <summary>The Java <c>TrackerBinding</c>'s mutators. Each bumps <c>LockVersion</c> once: there is no <c>@Version</c> to do it.</summary>
public sealed partial class TrackerBinding
{
    internal static TrackerBinding Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string provider,
        string baseUrl,
        string externalProject,
        string config,
        bool isDefault,
        bool enabled,
        Guid creatorId,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Provider = provider,
            BaseUrl = baseUrl,
            ExternalProject = externalProject,
            Config = config,
            IsDefault = isDefault,
            Enabled = enabled,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = creatorId,
        };

    /// <summary>A null member is left as stored.</summary>
    internal void Apply(string? externalProject, string? config, bool? isDefault, bool? enabled, Guid actorId, DateTimeOffset now)
    {
        ExternalProject = externalProject ?? ExternalProject;
        Config = config ?? Config;
        IsDefault = isDefault ?? IsDefault;
        Enabled = enabled ?? Enabled;
        UpdatedBy = actorId;
        Touch(now);
    }

    internal void SetDefault(bool isDefault, DateTimeOffset now)
    {
        IsDefault = isDefault;
        Touch(now);
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
