using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ReviewCommentConfiguration : IEntityTypeConfiguration<ReviewComment>
{
    public void Configure(EntityTypeBuilder<ReviewComment> builder)
    {
        builder.ToTable("review_comment");

        builder.HasKey(e => e.Id).HasName("review_comment_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReviewId, e.CreatedAt }, "ix_review_comment_review");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReviewId)
            .HasColumnName("review_id");

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        builder.Property(e => e.AnchorType)
            .HasColumnName("anchor_type");

        builder.Property(e => e.AnchorId)
            .HasColumnName("anchor_id");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.ResolvedAt)
            .HasColumnName("resolved_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.ResolvedBy)
            .HasColumnName("resolved_by");

        builder.HasOne<ReviewComment>().WithMany()
            .HasForeignKey(d => d.ParentId)
            .HasConstraintName("review_comment_parent_id_fkey");

        builder.HasOne<Review>().WithMany()
            .HasForeignKey(d => d.ReviewId)
            .HasConstraintName("review_comment_review_id_fkey");
    }
}
