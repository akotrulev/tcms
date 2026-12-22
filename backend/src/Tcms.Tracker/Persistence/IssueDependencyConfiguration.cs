using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueDependencyConfiguration : IEntityTypeConfiguration<IssueDependency>
{
    public void Configure(EntityTypeBuilder<IssueDependency> builder)
    {
        builder.ToTable("issue_dependency");

        builder.HasKey(e => new { e.CompanyId, e.IssueId, e.NeedsIssueId }).HasName("issue_dependency_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.NeedsIssueId, e.IssueId }, "ix_issue_dependency_needs");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.NeedsIssueId)
            .HasColumnName("needs_issue_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_dependency_issue_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.NeedsIssueId)
            .HasConstraintName("issue_dependency_needs_issue_id_fkey");
    }
}
