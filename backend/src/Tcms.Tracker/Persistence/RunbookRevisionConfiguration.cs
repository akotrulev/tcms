using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookRevisionConfiguration : IEntityTypeConfiguration<RunbookRevision>
{
    public void Configure(EntityTypeBuilder<RunbookRevision> builder)
    {
        builder.ToTable("runbook_revision");

        builder.HasKey(e => e.Id).HasName("runbook_revision_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RunbookId, e.TestId, e.Id }, "ix_runbook_revision_history").IsDescending(false, false, false, true);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RunbookId)
            .HasColumnName("runbook_id");

        builder.Property(e => e.TestId)
            .HasColumnName("test_id");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.Carries)
            .HasColumnName("carries")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.CaseKeys)
            .HasColumnName("case_keys")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.ByToken)
            .HasColumnName("by_token");

        builder.HasOne<Runbook>().WithMany()
            .HasForeignKey(d => d.RunbookId)
            .HasConstraintName("runbook_revision_runbook_id_fkey");

        builder.HasOne<RunbookTest>().WithMany()
            .HasForeignKey(d => d.TestId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("runbook_revision_test_id_fkey");
    }
}
