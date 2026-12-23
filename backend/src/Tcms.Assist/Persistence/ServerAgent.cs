using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ServerAgent.Behaviour.cs.
namespace Tcms.Assist.Persistence;

/// <summary>
/// At most one a project: the model and key unattended AI work runs on. The unique constraint also serves the lookup by project.
/// </summary>
public sealed partial class ServerAgent : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ServerAgent()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Provider { get; private set; }

    public string Model { get; private set; }

    /// <summary>
    /// AES-256-GCM through SecretCipher, the notification_channel way. Never exported: ExportRedactions drops it, and never returned by the API, which shows key_hint.
    /// </summary>
    public byte[] KeyCiphertext { get; private set; }

    /// <summary>
    /// The last four characters of the key, for recognition only.
    /// </summary>
    public string KeyHint { get; private set; }

    public bool Enabled { get; private set; }

    public long MonthlyTokenBudget { get; private set; }

    /// <summary>
    /// Set when the vendor refuses the key; a new key clears it.
    /// </summary>
    public DateTime? KeyRefusedAt { get; private set; }

    public string? KeyRefusedCode { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// Whether a digest of this project is queued each day.
    /// </summary>
    public bool DailyDigest { get; private set; }
}
