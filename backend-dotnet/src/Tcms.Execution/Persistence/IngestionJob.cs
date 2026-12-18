using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IngestionJob.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class IngestionJob : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IngestionJob()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid? RunId { get; private set; }

    public string Format { get; private set; }

    public string IdempotencyKey { get; private set; }

    public string? RawPayload { get; private set; }

    public string? RawStorageKey { get; private set; }

    public string Status { get; private set; }

    public int MatchedCount { get; private set; }

    public int UnmatchedCount { get; private set; }

    public string? Error { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
