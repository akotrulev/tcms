using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class DocPageVersionConfiguration : IEntityTypeConfiguration<DocPageVersion>
{
    public void Configure(EntityTypeBuilder<DocPageVersion> builder)
    {
        builder.ToTable("doc_page_version");

        builder.HasKey(e => e.Id).HasName("doc_page_version_pkey");

        builder.HasIndex(e => new { e.PageId, e.VersionNo }, "uq_doc_page_version").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PageId)
            .HasColumnName("page_id");

        builder.Property(e => e.VersionNo)
            .HasColumnName("version_no");

        builder.Property(e => e.Snapshot)
            .HasColumnName("snapshot")
            .HasColumnType("jsonb");

        builder.Property(e => e.ContentHash)
            .HasColumnName("content_hash");

        builder.Property(e => e.ChangeComment)
            .HasColumnName("change_comment");

        builder.Property(e => e.Pinned)
            .HasColumnName("pinned");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<DocPage>().WithMany()
            .HasForeignKey(d => d.PageId)
            .HasConstraintName("doc_page_version_page_id_fkey");
    }
}
