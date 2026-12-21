namespace Tcms.Integration.Persistence;

/// <summary>One repository's webhook (plan 038). There is no <c>lock_version</c>: the unique repository index settles a race.</summary>
public sealed partial class GithubConnection
{
    internal static GithubConnection Connect(
        Guid id, Guid companyId, Guid projectId, Guid repositoryId, byte[] sealedSecret, Guid userId, DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            RepositoryId = repositoryId,
            Secret = sealedSecret,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = userId,
        };

    /// <summary>A new secret under the same address: every delivery signed the old way is refused from here on.</summary>
    internal void Rotate(byte[] sealedSecret, Guid userId, DateTimeOffset now)
    {
        Secret = sealedSecret;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = userId;
    }

    /// <summary>A signed delivery arrived. <paramref name="fullName"/> is what GitHub calls the repository, when it said.</summary>
    internal void Delivered(string? fullName, DateTimeOffset now)
    {
        LastDeliveryAt = now.UtcDateTime;
        RepositoryFullName = fullName ?? RepositoryFullName;
    }

    internal void Refused(DateTimeOffset now) => LastRefusedAt = now.UtcDateTime;
}
