using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TrackerIdentity.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// ONE PERSON&apos;S connection to one tracker host (004 D2) — theirs, served to nobody else. Keyed to the HOST rather than to a binding, so one connect serves every project in this company bound to that site. RLS gives COMPANY isolation; the per-person half is TrackerIdentityService filtering on user_id = the caller, and no endpoint anywhere returns another person&apos;s row. STATED COST: a person in two companies bound to the same Jira site connects twice.
/// </summary>
public sealed partial class TrackerIdentity : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TrackerIdentity()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// The person whose credential this is. No foreign key, for storage.blob&apos;s reason: app_user is instance-level (ERD §0.1&apos;s exception list) and `integration` never resolves this id to a person — it is an opaque UUID here, exactly as owner_id is in `storage`.
    /// </summary>
    public Guid UserId { get; private set; }

    public string Provider { get; private set; }

    public string BaseUrl { get; private set; }

    /// <summary>
    /// PAT, and the CHECK says so (004 D3). A PAT is the only mechanism on all three providers that is entirely user-side — no app registration, no tenant config, no redirect URI — so it is what ships first. Relaxing this CHECK is the OAuth slice&apos;s first line; refresh_token, scopes and expires_at are already here so that slice is not a table redesign.
    /// </summary>
    public string AuthMethod { get; private set; }

    /// <summary>
    /// The PAT / API token, AES-GCM via SecretCipher (nonce prepended). Recoverable rather than digested because the server has to PRESENT it — the argument SecretCipher&apos;s header makes for notification_channel.secret, now once per person rather than once per project.
    /// </summary>
    public byte[] Secret { get; private set; }

    /// <summary>
    /// Four end-anchored characters. Recognition, never a credential — SecretHint&apos;s rule. Served to the person whose row it is and to NOBODY else: /tracker/connected-members must not carry it (D19), and a test closes that response&apos;s key set rather than naming the leaks it thought of.
    /// </summary>
    public string? SecretHint { get; private set; }

    /// <summary>
    /// The person&apos;s own tracker login. Jira Cloud&apos;s Basic auth needs the email beside the token; NULL for the providers that do not. Personal information, so it shares secret_hint&apos;s audience: theirs alone.
    /// </summary>
    public string? AccountId { get; private set; }

    /// <summary>
    /// Always NULL under PAT. Present from V73 so OAuth is a second auth_method rather than a second table — D3&apos;s trick, applied deliberately this time.
    /// </summary>
    public byte[]? RefreshToken { get; private set; }

    public string? Scopes { get; private set; }

    /// <summary>
    /// When the token dies. NOT OPTIONAL METADATA: Jira Cloud has enforced a maximum one-year token life since Dec 2024, so every Jira Cloud row here has a death date by construction, and the connections page shows the date on the first screen rather than in a drawer.
    /// </summary>
    public DateTime? ExpiresAt { get; private set; }

    /// <summary>
    /// What the tracker said the last time a call with this credential failed; NULL after a success. The ERD&apos;s sentence, now per person: &quot;an expired Jira token that silently stops creating defects — while runs keep passing and failing — is the realistic failure and is invisible otherwise.&quot; The TEXT is the person&apos;s own to read; connected-members shows a STATE.
    /// </summary>
    public string? LastError { get; private set; }

    public DateTime? LastCheckedAt { get; private set; }

    public bool Enabled { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public long LockVersion { get; private set; }
}
