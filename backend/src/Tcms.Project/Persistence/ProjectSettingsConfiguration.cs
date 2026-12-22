using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ProjectSettingsConfiguration : IEntityTypeConfiguration<ProjectSettings>
{
    public void Configure(EntityTypeBuilder<ProjectSettings> builder)
    {
        builder.ToTable("project_settings");

        builder.HasKey(e => e.ProjectId).HasName("project_settings_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "ix_project_settings_company");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReviewEnabledCase)
            .HasColumnName("review_enabled_case");

        builder.Property(e => e.ReviewEnabledSuite)
            .HasColumnName("review_enabled_suite");

        builder.Property(e => e.ReviewEnabledPlan)
            .HasColumnName("review_enabled_plan");

        builder.Property(e => e.RequiredPeerReviews)
            .HasColumnName("required_peer_reviews");

        builder.Property(e => e.AuthorMayApproveOwnWork)
            .HasColumnName("author_may_approve_own_work");

        builder.Property(e => e.EditAfterApproval)
            .HasColumnName("edit_after_approval")
            .HasDefaultValueSql("'RETAIN'::text");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.RequireApprovedCaseForRun)
            .HasColumnName("require_approved_case_for_run");

        builder.Property(e => e.ReviewEnabledDoc)
            .HasColumnName("review_enabled_doc");

        builder.Property(e => e.ReviewEnabledIssue)
            .HasColumnName("review_enabled_issue");

        builder.Property(e => e.TrackTime)
            .HasColumnName("track_time")
            .HasDefaultValue(true);

        builder.Property(e => e.ReleaseAreaLimit)
            .HasColumnName("release_area_limit")
            .HasDefaultValue((short)9);

        builder.HasOne<Project>().WithOne()
            .HasForeignKey<ProjectSettings>(d => d.ProjectId)
            .HasConstraintName("project_settings_project_id_fkey");
    }
}
