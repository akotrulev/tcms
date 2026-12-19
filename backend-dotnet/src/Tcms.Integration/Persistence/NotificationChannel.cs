using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in NotificationChannel.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// Where one project sends its notices — an incoming webhook or a mail recipient list. PROJECT-level and never person-level: a per-user digest is a different table with a different unsubscribe story, and mixing the two would make &quot;who gets told&quot; answerable two ways. Written only by `integration`; every other module reaches it through an outbox event.
/// </summary>
public sealed partial class NotificationChannel : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private NotificationChannel()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// SLACK, TEAMS or EMAIL — which adapter delivers, and therefore what `config` and `secret` mean. Three from the start on the plan&apos;s own reasoning for the issue-tracker port: a port with a single implementation always leaks that implementation&apos;s vocabulary.
    /// </summary>
    public string Kind { get; private set; }

    public string Name { get; private set; }

    public bool Enabled { get; private set; }

    /// <summary>
    /// The kind-specific settings that are NOT credentials — an EMAIL channel&apos;s recipients today. Anything an operator may read back goes here; anything that authenticates goes in `secret`, because this column is returned over the wire and that one never is.
    /// </summary>
    public string Config { get; private set; }

    /// <summary>
    /// The webhook URL, AES-GCM ciphertext, key from the environment (plan §6r). Encrypted rather than digested because unlike an API token this value has to be RECOVERABLE to be used, so the api_token_lookup trick is not available. NULL for EMAIL, which authenticates as the instance&apos;s relay and therefore has no credential of its own on the row. Never returned, never in an outbox payload, never in `notification_delivery.error`.
    /// </summary>
    public byte[]? Secret { get; private set; }

    /// <summary>
    /// The last few characters of the secret, masked — enough for a person to recognise WHICH webhook is configured and not enough to post to it. The only part of the credential that ever leaves this table.
    /// </summary>
    public string? SecretHint { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public long LockVersion { get; private set; }
}
