using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueLabelAssignmentConfiguration : IEntityTypeConfiguration<IssueLabelAssignment>
{
    public void Configure(EntityTypeBuilder<IssueLabelAssignment> builder)
    {
        builder.ToTable("issue_label_assignment");

        builder.HasKey(e => new { e.CompanyId, e.IssueId, e.LabelId }).HasName("issue_label_assignment_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.LabelId }, "ix_issue_label_assignment_label");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.LabelId)
            .HasColumnName("label_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_label_assignment_issue_id_fkey");

        builder.HasOne<IssueLabel>().WithMany()
            .HasForeignKey(d => d.LabelId)
            .HasConstraintName("issue_label_assignment_label_id_fkey");
    }
}
