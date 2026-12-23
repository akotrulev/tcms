using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookTestConfiguration : IEntityTypeConfiguration<RunbookTest>
{
    public void Configure(EntityTypeBuilder<RunbookTest> builder)
    {
        builder.ToTable("runbook_test");

        builder.HasKey(e => e.Id).HasName("runbook_test_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RunbookId, e.Number }, "uq_runbook_test_number").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RunbookId)
            .HasColumnName("runbook_id");

        builder.Property(e => e.Number)
            .HasColumnName("number");

        builder.Property(e => e.RevisionId)
            .HasColumnName("revision_id");

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.EveryRun)
            .HasColumnName("every_run");

        builder.Property(e => e.RetiredAt)
            .HasColumnName("retired_at");

        builder.HasOne<Runbook>().WithMany()
            .HasForeignKey(d => d.RunbookId)
            .HasConstraintName("runbook_test_runbook_id_fkey");

        builder.HasOne<Stack>().WithMany()
            .HasForeignKey(d => d.StackId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("runbook_test_stack_id_fkey");
    }
}
