using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class SuiteConfiguration : IEntityTypeConfiguration<Suite>
{
    public void Configure(EntityTypeBuilder<Suite> builder)
    {
        builder.ToTable("suite");

        builder.HasKey(e => e.Id).HasName("suite_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "suite_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.KeySeq }, "suite_key_seq_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "suite_project_idx").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_suite_key").IsUnique();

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

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.LifecycleStatus)
            .HasColumnName("lifecycle_status")
            .HasDefaultValueSql("'DRAFT'::text");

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
    }
}
