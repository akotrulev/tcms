using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueTypeConfiguration : IEntityTypeConfiguration<IssueType>
{
    public void Configure(EntityTypeBuilder<IssueType> builder)
    {
        builder.ToTable("issue_type");

        builder.HasKey(e => e.Id).HasName("issue_type_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Position }, "ix_issue_type_project");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Name }, "uq_issue_type_name").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Level)
            .HasColumnName("level");

        builder.Property(e => e.CountsTowardCompletion)
            .HasColumnName("counts_toward_completion")
            .HasDefaultValue(true);

        builder.Property(e => e.IconCode)
            .HasColumnName("icon_code");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.NeedsRefinement)
            .HasColumnName("needs_refinement");

        builder.Property(e => e.IsDefect)
            .HasColumnName("is_defect");
    }
}
