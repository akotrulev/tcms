using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Storage.Persistence;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachment");

        builder.HasKey(e => e.Id).HasName("attachment_pkey");

        builder.HasIndex(e => new { e.OwnerType, e.OwnerId }, "attachment_owner_idx");

        builder.HasIndex(e => new { e.CompanyId, e.OwnerType, e.CreatedAt }, "idx_attachment_owner_created");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "idx_attachment_project");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.OwnerType)
            .HasColumnName("owner_type");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

        builder.Property(e => e.StorageKey)
            .HasColumnName("storage_key");

        builder.Property(e => e.Filename)
            .HasColumnName("filename");

        builder.Property(e => e.ContentType)
            .HasColumnName("content_type");

        builder.Property(e => e.SizeBytes)
            .HasColumnName("size_bytes");

        builder.Property(e => e.Checksum)
            .HasColumnName("checksum");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");
    }
}
