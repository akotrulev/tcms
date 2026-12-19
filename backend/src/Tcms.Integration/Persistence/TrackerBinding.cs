using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TrackerBinding.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// One TCMS project&apos;s mapping to one tracker project (004 D1) — a Jira project key, or an ADO organization + team project. MANY per project, exactly one default. HOLDS NO CREDENTIAL and has no column one could be put in (D2): the credential is each person&apos;s own tracker_identity row, keyed to this row&apos;s host.
/// </summary>
public sealed partial class TrackerBinding : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TrackerBinding()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Which adapter reads this binding. CHECKED here and deliberately NOT on defect_link.provider or doc_link.external_provider (D9/D20): this value SELECTS an adapter that must exist, those RECORD what some adapter said. Not updatable by the API — identities are keyed to the host, so a binding that changed provider or host would silently start using different people&apos;s credentials.
    /// </summary>
    public string Provider { get; private set; }

    /// <summary>
    /// The tracker site. https:// only, enforced BOTH at the write (OutboundUrlGuard) and by the CHECK here — the guard also refuses private, loopback, link-local and unique-local destinations AFTER DNS resolution, which no CHECK can see. Not updatable: see provider.
    /// </summary>
    public string BaseUrl { get; private set; }

    /// <summary>
    /// The Jira project key (PAY), or ADO&apos;s org/teamProject. Free text — this product knows no tracker&apos;s naming rules and refusing a shape it guessed at would reject a real project.
    /// </summary>
    public string ExternalProject { get; private set; }

    /// <summary>
    /// Per-provider settings the adapter reads — the issue type to file, a default area path, the JQL/WIQL scope clause the search is narrowed by. JSONB because the keys are the ADAPTER&apos;s; each adapter validates its own on the write and refuses with 400 on errors.config.
    /// </summary>
    public string Config { get; private set; }

    /// <summary>
    /// Where POST .../tracker/issues files when the request names no binding. Exactly one per project, enforced by tracker_binding_default_idx: the first binding becomes the default whether or not it said so, and deleting the default promotes the oldest remaining one — so there is never zero and never two.
    /// </summary>
    public bool IsDefault { get; private set; }

    /// <summary>
    /// A disabled binding is skipped by search, preview and filing, and links made through it render degraded. Kept rather than deleted so the links keep resolving a provider and a host.
    /// </summary>
    public bool Enabled { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
