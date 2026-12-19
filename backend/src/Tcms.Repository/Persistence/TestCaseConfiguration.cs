using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class TestCaseConfiguration : IEntityTypeConfiguration<TestCase>
{
    public void Configure(EntityTypeBuilder<TestCase> builder)
    {
        builder.ToTable("test_case");

        builder.HasKey(e => e.Id).HasName("test_case_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.AutomationKey }, "test_case_automation_key_idx")
            .IsUnique()
            .HasFilter("(automation_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "test_case_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.KeySeq }, "test_case_key_seq_idx");

        builder.HasIndex(e => e.Key, "test_case_key_trgm_idx")
            .HasMethod("gin")
            .HasOperators(new[] { "gin_trgm_ops" });

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.LifecycleStatus }, "test_case_lifecycle_idx").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => e.SearchVector, "test_case_search_idx").HasMethod("gin");

        builder.HasIndex(e => new { e.CompanyId, e.SuiteId }, "test_case_suite_idx").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => e.Title, "test_case_title_trgm_idx")
            .HasMethod("gin")
            .HasOperators(new[] { "gin_trgm_ops" });

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_test_case_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.KeySeq)
            .HasColumnName("key_seq");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.Objective)
            .HasColumnName("objective");

        builder.Property(e => e.StepFormat)
            .HasColumnName("step_format")
            .HasDefaultValueSql("'STRUCTURED'::text");

        builder.Property(e => e.GherkinSource)
            .HasColumnName("gherkin_source");

        builder.Property(e => e.ExpectedOutcome)
            .HasColumnName("expected_outcome");

        builder.Property(e => e.Priority)
            .HasColumnName("priority")
            .HasDefaultValueSql("'MEDIUM'::text");

        builder.Property(e => e.Severity)
            .HasColumnName("severity");

        builder.Property(e => e.EstimatedDurationSec)
            .HasColumnName("estimated_duration_sec");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

        builder.Property(e => e.LifecycleStatus)
            .HasColumnName("lifecycle_status")
            .HasDefaultValueSql("'DRAFT'::text");

        builder.Property(e => e.AutomationStatus)
            .HasColumnName("automation_status")
            .HasDefaultValueSql("'MANUAL'::text");

        builder.Property(e => e.AutomationKey)
            .HasColumnName("automation_key");

        builder.Property(e => e.NotAutomatableReason)
            .HasColumnName("not_automatable_reason");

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

        builder.Property(e => e.SearchVector)
            .HasColumnName("search_vector")
            .HasComputedColumnSql("(setweight(to_tsvector('english'::regconfig, COALESCE(title, ''::text)), 'A'::\"char\") || setweight(to_tsvector('english'::regconfig, ((((((COALESCE(description, ''::text) || ' '::text) || COALESCE(objective, ''::text)) || ' '::text) || COALESCE(expected_outcome, ''::text)) || ' '::text) || COALESCE(gherkin_source, ''::text))), 'B'::\"char\"))", true);

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.Property(e => e.ImportedSource)
            .HasColumnName("imported_source");

        builder.Property(e => e.ImportedPath)
            .HasColumnName("imported_path");

        builder.Property(e => e.ImportedLine)
            .HasColumnName("imported_line");

        builder.HasOne<Suite>().WithMany()
            .HasForeignKey(d => d.SuiteId)
            .HasConstraintName("test_case_suite_id_fkey");
    }
}
