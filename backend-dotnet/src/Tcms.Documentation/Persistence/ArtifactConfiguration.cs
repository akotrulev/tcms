using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class ArtifactConfiguration : IEntityTypeConfiguration<Artifact>
{
    public void Configure(EntityTypeBuilder<Artifact> builder)
    {
        builder.ToTable("artifact");

        builder.HasKey(e => e.Id).HasName("artifact_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "artifact_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Scope)
            .HasColumnName("scope");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.PlanId)
            .HasColumnName("plan_id");

        builder.Property(e => e.Category)
            .HasColumnName("category");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'ACTIVE'::text");

        builder.Property(e => e.SupersededById)
            .HasColumnName("superseded_by_id");

        builder.Property(e => e.AttachmentId)
            .HasColumnName("attachment_id");

        builder.Property(e => e.DocPageId)
            .HasColumnName("doc_page_id");

        builder.Property(e => e.ExternalUrl)
            .HasColumnName("external_url");

        builder.Property(e => e.ReportArtifactId)
            .HasColumnName("report_artifact_id");

        builder.Property(e => e.WriteOnce)
            .HasColumnName("write_once");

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

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.HasOne<DocPage>().WithMany()
            .HasForeignKey(d => d.DocPageId)
            .HasConstraintName("artifact_doc_page_id_fkey");

        builder.HasOne<Artifact>().WithMany()
            .HasForeignKey(d => d.SupersededById)
            .HasConstraintName("artifact_superseded_by_id_fkey");
    }
}
