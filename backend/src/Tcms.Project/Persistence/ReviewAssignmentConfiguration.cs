using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ReviewAssignmentConfiguration : IEntityTypeConfiguration<ReviewAssignment>
{
    public void Configure(EntityTypeBuilder<ReviewAssignment> builder)
    {
        builder.ToTable("review_assignment");

        builder.HasKey(e => e.Id).HasName("review_assignment_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.AssigneeUserId }, "ix_review_assignment_assignee_user").HasFilter("(assignee_user_id IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ReviewId, e.AssignedAt }, "ix_review_assignment_review");

        builder.HasIndex(e => new { e.CompanyId, e.ReviewId, e.AssigneeTeamId }, "uq_review_assignment_team")
            .IsUnique()
            .HasFilter("(assignee_team_id IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ReviewId, e.AssigneeUserId }, "uq_review_assignment_user")
            .IsUnique()
            .HasFilter("(assignee_user_id IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReviewId)
            .HasColumnName("review_id");

        builder.Property(e => e.AssigneeUserId)
            .HasColumnName("assignee_user_id");

        builder.Property(e => e.AssigneeTeamId)
            .HasColumnName("assignee_team_id");

        builder.Property(e => e.AssignedAt)
            .HasColumnName("assigned_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.AssignedBy)
            .HasColumnName("assigned_by");

        builder.HasOne<Review>().WithMany()
            .HasForeignKey(d => d.ReviewId)
            .HasConstraintName("review_assignment_review_id_fkey");
    }
}
