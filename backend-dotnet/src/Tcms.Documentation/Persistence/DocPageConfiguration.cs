using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class DocPageConfiguration : IEntityTypeConfiguration<DocPage>
{
    public void Configure(EntityTypeBuilder<DocPage> builder)
    {
        builder.ToTable("doc_page");

        builder.HasKey(e => e.Id).HasName("doc_page_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "doc_page_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.KeySeq }, "doc_page_key_seq_idx");

        builder.HasIndex(e => e.Path, "doc_page_path_idx").HasMethod("gist");

        builder.HasIndex(e => e.SearchVector, "doc_page_search_idx").HasMethod("gin");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_doc_page_key").IsUnique();

        builder.HasIndex(e => new { e.CompanyId, e.SubjectType, e.SubjectId }, "uq_doc_page_subject")
            .IsUnique()
            .HasFilter("((subject_id IS NOT NULL) AND (deleted_at IS NULL))");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.SpaceId)
            .HasColumnName("space_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.KeySeq)
            .HasColumnName("key_seq");

        builder.Property(e => e.Path)
            .HasColumnName("path");

        builder.Property(e => e.Slug)
            .HasColumnName("slug");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'DRAFT'::text");

        builder.Property(e => e.CurrentVersionNo)
            .HasColumnName("current_version_no")
            .HasDefaultValue(1);

        builder.Property(e => e.SearchVector)
            .HasColumnName("search_vector");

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

        builder.Property(e => e.SubjectType)
            .HasColumnName("subject_type");

        builder.Property(e => e.SubjectId)
            .HasColumnName("subject_id");

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.HasOne<DocPage>().WithMany()
            .HasForeignKey(d => d.ParentId)
            .HasConstraintName("doc_page_parent_id_fkey");

        builder.HasOne<DocSpace>().WithMany()
            .HasForeignKey(d => d.SpaceId)
            .HasConstraintName("doc_page_space_id_fkey");
    }
}
