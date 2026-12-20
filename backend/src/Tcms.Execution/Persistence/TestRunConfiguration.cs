using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class TestRunConfiguration : IEntityTypeConfiguration<TestRun>
{
    public void Configure(EntityTypeBuilder<TestRun> builder)
    {
        builder.ToTable("test_run");

        builder.HasKey(e => e.Id).HasName("test_run_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId }, "ix_test_run_release");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "test_run_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.KeySeq }, "test_run_key_seq_idx");

        builder.HasIndex(e => new { e.CompanyId, e.PlanId }, "test_run_plan_idx").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.ReleaseSortKey }, "test_run_release_idx");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_test_run_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.PlanId)
            .HasColumnName("plan_id");

        builder.Property(e => e.ConfigurationId)
            .HasColumnName("configuration_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.KeySeq)
            .HasColumnName("key_seq");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'NOT_STARTED'::text");

        builder.Property(e => e.ReleaseVersion)
            .HasColumnName("release_version");

        builder.Property(e => e.ReleaseSortKey)
            .HasColumnName("release_sort_key");

        builder.Property(e => e.BuildNumber)
            .HasColumnName("build_number");

        builder.Property(e => e.CommitSha)
            .HasColumnName("commit_sha");

        builder.Property(e => e.Branch)
            .HasColumnName("branch");

        builder.Property(e => e.Source)
            .HasColumnName("source")
            .HasDefaultValueSql("'MANUAL'::text");

        builder.Property(e => e.StartedAt)
            .HasColumnName("started_at");

        builder.Property(e => e.CompletedAt)
            .HasColumnName("completed_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.DeletedAt)
            .HasColumnName("deleted_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version");

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.Property(e => e.ScopeRequest)
            .HasColumnName("scope_request")
            .HasColumnType("jsonb");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.ReleaseStack)
            .HasColumnName("release_stack");

        builder.HasOne<Configuration>().WithMany()
            .HasForeignKey(d => d.ConfigurationId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("test_run_configuration_id_fkey");

        builder.HasOne<TestPlan>().WithMany()
            .HasForeignKey(d => d.PlanId)
            .HasConstraintName("test_run_plan_id_fkey");
    }
}
