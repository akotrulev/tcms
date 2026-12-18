using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class StepOutcomeConfiguration : IEntityTypeConfiguration<StepOutcome>
{
    public void Configure(EntityTypeBuilder<StepOutcome> builder)
    {
        builder.ToTable("step_result");

        builder.HasKey(e => e.Id).HasName("step_result_pkey");

        builder.HasIndex(e => new { e.ExecutionId, e.StepId }, "uq_step_result").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ExecutionId)
            .HasColumnName("execution_id");

        builder.Property(e => e.StepId)
            .HasColumnName("step_id");

        builder.Property(e => e.StatusId)
            .HasColumnName("status_id");

        builder.Property(e => e.Comment)
            .HasColumnName("comment");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version");

        builder.HasOne<TestExecution>().WithMany()
            .HasForeignKey(d => d.ExecutionId)
            .HasConstraintName("step_result_execution_id_fkey");
    }
}
