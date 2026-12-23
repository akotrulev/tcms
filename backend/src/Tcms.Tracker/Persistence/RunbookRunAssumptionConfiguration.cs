using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookRunAssumptionConfiguration : IEntityTypeConfiguration<RunbookRunAssumption>
{
    public void Configure(EntityTypeBuilder<RunbookRunAssumption> builder)
    {
        builder.ToTable("runbook_run_assumption");

        builder.HasKey(e => e.Id).HasName("runbook_run_assumption_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RunId, e.Id }, "ix_runbook_run_assumption_run");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Question)
            .HasColumnName("question");

        builder.Property(e => e.Assumed)
            .HasColumnName("assumed");

        builder.Property(e => e.Answer)
            .HasColumnName("answer");

        builder.Property(e => e.ConfirmedBy)
            .HasColumnName("confirmed_by");

        builder.Property(e => e.ConfirmedAt)
            .HasColumnName("confirmed_at");

        builder.Property(e => e.Correction)
            .HasColumnName("correction");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("runbook_run_assumption_issue_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("runbook_run_assumption_run_id_fkey");
    }
}
