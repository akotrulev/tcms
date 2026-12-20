using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class ConditionConfiguration : IEntityTypeConfiguration<Condition>
{
    public void Configure(EntityTypeBuilder<Condition> builder)
    {
        builder.ToTable("condition");

        builder.HasKey(e => e.Id).HasName("condition_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.ImportedKey }, "condition_imported_key_idx")
            .IsUnique()
            .HasFilter("((imported_key IS NOT NULL) AND (deleted_at IS NULL))");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "condition_project_idx").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => e.SearchVector, "condition_search_idx").HasMethod("gin");

        builder.HasIndex(e => e.Title, "condition_title_trgm_idx")
            .HasMethod("gin")
            .HasOperators(new[] { "gin_trgm_ops" });

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Type)
            .HasColumnName("type");

        builder.Property(e => e.Body)
            .HasColumnName("body")
            .HasColumnType("jsonb");

        builder.Property(e => e.Parameters)
            .HasColumnName("parameters")
            .HasColumnType("jsonb");

        builder.Property(e => e.UsageCount)
            .HasColumnName("usage_count");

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
            .HasComputedColumnSql("(setweight(to_tsvector('english'::regconfig, COALESCE(title, ''::text)), 'A'::\"char\") || setweight(jsonb_to_tsvector('english'::regconfig, body, '[\"string\"]'::jsonb), 'B'::\"char\"))", true);

        builder.Property(e => e.ImportedKey)
            .HasColumnName("imported_key");
    }
}
