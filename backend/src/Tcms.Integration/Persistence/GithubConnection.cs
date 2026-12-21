using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in GithubConnection.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// One connected repository: the id doubles as the hook id in the delivery address, and the secret verifies each delivery&apos;s signature. Disconnecting deletes the row; issue_pull_request keeps what already happened.
/// </summary>
public sealed partial class GithubConnection : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private GithubConnection()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid RepositoryId { get; private set; }

    /// <summary>
    /// AES-GCM through SecretCipher, the notification_channel way. Never exported: ExportRedactions drops it.
    /// </summary>
    public byte[] Secret { get; private set; }

    /// <summary>
    /// owner/name as the last delivery said; NULL until one arrives.
    /// </summary>
    public string? RepositoryFullName { get; private set; }

    public DateTime? LastDeliveryAt { get; private set; }

    public DateTime? LastRefusedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }
}
