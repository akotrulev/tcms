using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class TestExecutionConfiguration : IEntityTypeConfiguration<TestExecution>
{
    public void Configure(EntityTypeBuilder<TestExecution> builder)
    {
        builder.ToTable("test_execution");

        builder.HasKey(e => e.Id).HasName("test_execution_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.AssigneeId }, "test_execution_assignee_idx").HasFilter("(executed_at IS NULL)");

        builder.HasIndex(e => new { e.CaseId, e.ExecutedAt }, "test_execution_case_history_idx").IsDescending(false, true);

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseSortKey, e.StatusId }, "test_execution_release_idx");

        builder.HasIndex(e => new { e.RunId, e.CaseId }, "uq_execution_run_case").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.CaseVersionId)
            .HasColumnName("case_version_id");

        builder.Property(e => e.StatusId)
            .HasColumnName("status_id");

        builder.Property(e => e.ReleaseVersion)
            .HasColumnName("release_version");

        builder.Property(e => e.ReleaseSortKey)
            .HasColumnName("release_sort_key");

        builder.Property(e => e.AssigneeId)
            .HasColumnName("assignee_id");

        builder.Property(e => e.ExecutedBy)
            .HasColumnName("executed_by");

        builder.Property(e => e.ExecutedByToken)
            .HasColumnName("executed_by_token");

        builder.Property(e => e.ExecutedAt)
            .HasColumnName("executed_at");

        builder.Property(e => e.DurationMs)
            .HasColumnName("duration_ms");

        builder.Property(e => e.Comment)
            .HasColumnName("comment");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.HasOne<TestRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("test_execution_run_id_fkey");
    }
}
