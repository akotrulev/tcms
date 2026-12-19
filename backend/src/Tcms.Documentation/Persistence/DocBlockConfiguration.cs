using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class DocBlockConfiguration : IEntityTypeConfiguration<DocBlock>
{
    public void Configure(EntityTypeBuilder<DocBlock> builder)
    {
        builder.ToTable("doc_block");

        builder.HasKey(e => e.Id).HasName("doc_block_pkey");

        builder.HasIndex(e => new { e.PageId, e.Position }, "doc_block_page_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PageId)
            .HasColumnName("page_id");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.BlockType)
            .HasColumnName("block_type");

        builder.Property(e => e.Content)
            .HasColumnName("content")
            .HasColumnType("jsonb");

        builder.Property(e => e.AnchorSlug)
            .HasColumnName("anchor_slug");

        builder.HasOne<DocPage>().WithMany()
            .HasForeignKey(d => d.PageId)
            .HasConstraintName("doc_block_page_id_fkey");
    }
}
