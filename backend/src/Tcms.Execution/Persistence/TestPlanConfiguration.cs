using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class TestPlanConfiguration : IEntityTypeConfiguration<TestPlan>
{
    public void Configure(EntityTypeBuilder<TestPlan> builder)
    {
        builder.ToTable("test_plan");

        builder.HasKey(e => e.Id).HasName("test_plan_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "test_plan_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.KeySeq }, "test_plan_key_seq_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.KeySeq }, "test_plan_working_list_idx")
            .IsDescending(false, false, true)
            .HasFilter("((deleted_at IS NULL) AND (archived_at IS NULL))");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_test_plan_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.KeySeq)
            .HasColumnName("key_seq");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'DRAFT'::text");

        builder.Property(e => e.MilestoneName)
            .HasColumnName("milestone_name");

        builder.Property(e => e.MilestoneDate)
            .HasColumnName("milestone_date");

        builder.Property(e => e.EntryCriteria)
            .HasColumnName("entry_criteria")
            .HasColumnType("jsonb");

        builder.Property(e => e.ExitCriteria)
            .HasColumnName("exit_criteria")
            .HasColumnType("jsonb");

        builder.Property(e => e.CurrentVersionNo)
            .HasColumnName("current_version_no")
            .HasDefaultValue(1);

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
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.Property(e => e.ScopeText)
            .HasColumnName("scope_text");

        builder.Property(e => e.OutOfScopeText)
            .HasColumnName("out_of_scope_text");

        builder.Property(e => e.ArchivedAt)
            .HasColumnName("archived_at");
    }
}
