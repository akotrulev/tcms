using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueFactConfiguration : IEntityTypeConfiguration<IssueFact>
{
    public void Configure(EntityTypeBuilder<IssueFact> builder)
    {
        builder.ToTable("issue_fact");

        builder.HasKey(e => e.IssueId).HasName("issue_fact_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.EpicId }, "ix_issue_fact_epic");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.StatusKind }, "ix_issue_fact_project");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId }, "ix_issue_fact_release");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.IssueKey)
            .HasColumnName("issue_key");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.TypeName)
            .HasColumnName("type_name");

        builder.Property(e => e.TypeLevel)
            .HasColumnName("type_level");

        builder.Property(e => e.CountsTowardCompletion)
            .HasColumnName("counts_toward_completion");

        builder.Property(e => e.StatusName)
            .HasColumnName("status_name");

        builder.Property(e => e.StatusKind)
            .HasColumnName("status_kind");

        builder.Property(e => e.EpicId)
            .HasColumnName("epic_id");

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        builder.Property(e => e.AssigneeId)
            .HasColumnName("assignee_id");

        builder.Property(e => e.EstimateHours)
            .HasColumnName("estimate_hours")
            .HasPrecision(8, 2);

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(e => e.StatusEnteredAt)
            .HasColumnName("status_entered_at");

        builder.Property(e => e.DoneAt)
            .HasColumnName("done_at");

        builder.Property(e => e.ReleaseAssignedAt)
            .HasColumnName("release_assigned_at");

        builder.Property(e => e.DeletedAt)
            .HasColumnName("deleted_at");

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.ReleaseIncludedAt)
            .HasColumnName("release_included_at");
    }
}
