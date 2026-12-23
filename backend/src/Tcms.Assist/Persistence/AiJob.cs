using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AiJob.Behaviour.cs.
namespace Tcms.Assist.Persistence;

/// <summary>
/// The record of who paid: kept with the project, never purged. WAITING and its reason are computed at read time from the server agent, the budget and the lease, never stored.
/// </summary>
public sealed partial class AiJob : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private AiJob()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Kind { get; private set; }

    public string Title { get; private set; }

    public string Input { get; private set; }

    public string? DedupeKey { get; private set; }

    public string Status { get; private set; }

    public bool Unattended { get; private set; }

    /// <summary>
    /// NULL is the product itself.
    /// </summary>
    public Guid? RequestedBy { get; private set; }

    /// <summary>
    /// Set at claim: SERVER_AGENT, or PERSON when paid_by ran it on their own key.
    /// </summary>
    public string? Payer { get; private set; }

    public Guid? PaidBy { get; private set; }

    public string? Provider { get; private set; }

    public string? Model { get; private set; }

    public long InputTokens { get; private set; }

    public long OutputTokens { get; private set; }

    /// <summary>
    /// The first day of the month the server agent&apos;s tokens count in; NULL when a person paid.
    /// </summary>
    public DateOnly? ServerAgentTokensMonth { get; private set; }

    public int Attempts { get; private set; }

    public DateTime NextAttemptAt { get; private set; }

    public DateTime? LeaseUntil { get; private set; }

    public string? ErrorCode { get; private set; }

    public string? Summary { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// What the job is about, such as a release, or NULL. No foreign key: the job is another module&apos;s record.
    /// </summary>
    public Guid? SubjectId { get; private set; }

    /// <summary>
    /// Which piece of the subject, such as one area&apos;s part, or NULL.
    /// </summary>
    public string? SubjectKey { get; private set; }
}
