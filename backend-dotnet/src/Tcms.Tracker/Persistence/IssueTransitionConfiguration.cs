using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueTransitionConfiguration : IEntityTypeConfiguration<IssueTransition>
{
    public void Configure(EntityTypeBuilder<IssueTransition> builder)
    {
        builder.ToTable("issue_transition");

        builder.HasKey(e => new { e.FromStatusId, e.ToStatusId }).HasName("issue_transition_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.FromStatusId }, "ix_issue_transition_from");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.FromStatusId)
            .HasColumnName("from_status_id");

        builder.Property(e => e.ToStatusId)
            .HasColumnName("to_status_id");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.FromStatusId)
            .HasConstraintName("issue_transition_from_status_id_fkey");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.ToStatusId)
            .HasConstraintName("issue_transition_to_status_id_fkey");
    }
}
