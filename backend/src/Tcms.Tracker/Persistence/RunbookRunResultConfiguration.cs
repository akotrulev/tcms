using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookRunResultConfiguration : IEntityTypeConfiguration<RunbookRunResult>
{
    public void Configure(EntityTypeBuilder<RunbookRunResult> builder)
    {
        builder.ToTable("runbook_run_result");

        builder.HasKey(e => e.Id).HasName("runbook_run_result_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RunId, e.TestId }, "uq_runbook_run_result_test").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.TestId)
            .HasColumnName("test_id");

        builder.Property(e => e.RevisionId)
            .HasColumnName("revision_id");

        builder.Property(e => e.Outcome)
            .HasColumnName("outcome");

        builder.Property(e => e.Checked)
            .HasColumnName("checked");

        builder.Property(e => e.Observed)
            .HasColumnName("observed");

        builder.Property(e => e.RecordedAt)
            .HasColumnName("recorded_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<RunbookRevision>().WithMany()
            .HasForeignKey(d => d.RevisionId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("runbook_run_result_revision_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("runbook_run_result_run_id_fkey");

        builder.HasOne<RunbookTest>().WithMany()
            .HasForeignKey(d => d.TestId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("runbook_run_result_test_id_fkey");
    }
}
