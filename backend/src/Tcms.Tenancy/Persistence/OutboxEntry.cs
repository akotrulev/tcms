// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in OutboxEntry.Behaviour.cs.
namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Transactional outbox. A failing Slack webhook must never roll back a test result (plan §5).
/// </summary>
public sealed partial class OutboxEntry : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private OutboxEntry()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string AggregateType { get; private set; }

    public Guid? AggregateId { get; private set; }

    public string EventType { get; private set; }

    public string Payload { get; private set; }

    public string Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTime? NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
