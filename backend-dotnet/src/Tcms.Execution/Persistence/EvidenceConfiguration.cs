using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class EvidenceConfiguration : IEntityTypeConfiguration<Evidence>
{
    public void Configure(EntityTypeBuilder<Evidence> builder)
    {
        builder.ToTable("evidence");

        builder.HasKey(e => e.Id).HasName("evidence_pkey");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ExecutionId)
            .HasColumnName("execution_id");

        builder.Property(e => e.StepResultId)
            .HasColumnName("step_result_id");

        builder.Property(e => e.AttachmentId)
            .HasColumnName("attachment_id");

        builder.Property(e => e.Caption)
            .HasColumnName("caption");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<TestExecution>().WithMany()
            .HasForeignKey(d => d.ExecutionId)
            .HasConstraintName("evidence_execution_id_fkey");

        builder.HasOne<StepOutcome>().WithMany()
            .HasForeignKey(d => d.StepResultId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("evidence_step_result_id_fkey");
    }
}
