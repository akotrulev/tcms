using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("review");

        builder.HasKey(e => e.Id).HasName("review_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.SubjectType, e.SubjectId, e.CreatedAt }, "ix_review_subject").IsDescending(false, false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.SubjectType, e.SubjectId }, "uq_review_open_per_subject")
            .IsUnique()
            .HasFilter("(state = 'IN_REVIEW'::text)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.SubjectType)
            .HasColumnName("subject_type");

        builder.Property(e => e.SubjectId)
            .HasColumnName("subject_id");

        builder.Property(e => e.SubjectVersionNo)
            .HasColumnName("subject_version_no");

        builder.Property(e => e.State)
            .HasColumnName("state")
            .HasDefaultValueSql("'IN_REVIEW'::text");

        builder.Property(e => e.RequiredPeerReviews)
            .HasColumnName("required_peer_reviews");

        builder.Property(e => e.ApprovedBy)
            .HasColumnName("approved_by");

        builder.Property(e => e.ApprovedAt)
            .HasColumnName("approved_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.HasOne<Project>().WithMany()
            .HasForeignKey(d => d.ProjectId)
            .HasConstraintName("review_project_id_fkey");
    }
}
