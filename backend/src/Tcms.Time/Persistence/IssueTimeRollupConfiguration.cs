using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Time.Persistence;

internal sealed class IssueTimeRollupConfiguration : IEntityTypeConfiguration<IssueTimeRollup>
{
    public void Configure(EntityTypeBuilder<IssueTimeRollup> builder)
    {
        builder.ToTable("issue_time_rollup");

        builder.HasKey(e => e.IssueId).HasName("issue_time_rollup_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "ix_issue_time_rollup_project");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ApprovedHours)
            .HasColumnName("approved_hours")
            .HasPrecision(10, 2);

        builder.Property(e => e.PendingHours)
            .HasColumnName("pending_hours")
            .HasPrecision(10, 2);

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");
    }
}
