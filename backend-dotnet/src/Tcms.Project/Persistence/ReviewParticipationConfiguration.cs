using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ReviewParticipationConfiguration : IEntityTypeConfiguration<ReviewParticipation>
{
    public void Configure(EntityTypeBuilder<ReviewParticipation> builder)
    {
        builder.ToTable("review_participation");

        builder.HasKey(e => e.Id).HasName("review_participation_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReviewId, e.CreatedAt }, "ix_review_participation_review");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReviewId)
            .HasColumnName("review_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Verdict)
            .HasColumnName("verdict");

        builder.Property(e => e.Comment)
            .HasColumnName("comment");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Review>().WithMany()
            .HasForeignKey(d => d.ReviewId)
            .HasConstraintName("review_participation_review_id_fkey");
    }
}
