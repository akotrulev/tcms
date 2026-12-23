using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReleasePackEntry.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// What to check for one issue of one cut release (plan 044): one sheet entry, rewritten in place.
/// </summary>
public sealed partial class ReleasePackEntry : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReleasePackEntry()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid ReleaseId { get; private set; }

    public Guid IssueId { get; private set; }

    public string Body { get; private set; }

    /// <summary>
    /// The open questions, an array of {question, assume}.
    /// </summary>
    public string Questions { get; private set; }

    public bool EvidenceOnly { get; private set; }

    /// <summary>
    /// A hash of the material the entry was written from.
    /// </summary>
    public string MaterialVersion { get; private set; }

    /// <summary>
    /// Who the write acted as.
    /// </summary>
    public Guid WrittenById { get; private set; }

    public DateTime WrittenAt { get; private set; }

    /// <summary>
    /// The person whose signed-in save holds the entry; NULL when it is not held.
    /// </summary>
    public Guid? EditedById { get; private set; }

    /// <summary>
    /// When a redraft was asked for: it lets one token write through a hold. NULL when none is waiting.
    /// </summary>
    public DateTime? RedraftRequestedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The issue has nothing a person can see on a screen.
    /// </summary>
    public bool NoScreen { get; private set; }
}
