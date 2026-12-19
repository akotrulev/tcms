using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReportArtifact.Behaviour.cs.
namespace Tcms.Reporting.Persistence;

public sealed partial class ReportArtifact : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReportArtifact()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// The saved definition this artifact was generated from, or NULL for an ad-hoc report. ON DELETE SET NULL since V28, matching report_job.definition_id: deleting a saved report leaves the files it produced, which become indistinguishable from ad-hoc ones because that is what they now are.
    /// </summary>
    public Guid? DefinitionId { get; private set; }

    /// <summary>
    /// What the bytes in storage_key are. JSON (V27) is the serialized ReportModel and is written for every job alongside the requested format — it is what the on-screen view reads, not a debug convenience.
    /// </summary>
    public string Format { get; private set; }

    public string StorageKey { get; private set; }

    /// <summary>
    /// Determinism: a report you cannot reproduce is a report nobody trusts (plan §6e).
    /// </summary>
    public string FilterSnapshot { get; private set; }

    public DateTime? DataWatermark { get; private set; }

    public Guid? GeneratedBy { get; private set; }

    public DateTime GeneratedAt { get; private set; }
}
