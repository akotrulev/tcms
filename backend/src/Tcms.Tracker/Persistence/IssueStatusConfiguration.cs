using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueStatusConfiguration : IEntityTypeConfiguration<IssueStatus>
{
    public void Configure(EntityTypeBuilder<IssueStatus> builder)
    {
        builder.ToTable("issue_status");

        builder.HasKey(e => e.Id).HasName("issue_status_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Position }, "ix_issue_status_project");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Name }, "uq_issue_status_name").IsUnique();

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "uq_issue_status_one_blocking")
            .IsUnique()
            .HasFilter("blocking");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Role }, "uq_issue_status_role")
            .IsUnique()
            .HasFilter("(role IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.Blocking)
            .HasColumnName("blocking");

        builder.Property(e => e.Role)
            .HasColumnName("role");
    }
}
