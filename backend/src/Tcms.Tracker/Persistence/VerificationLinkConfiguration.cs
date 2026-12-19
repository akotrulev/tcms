using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class VerificationLinkConfiguration : IEntityTypeConfiguration<VerificationLink>
{
    public void Configure(EntityTypeBuilder<VerificationLink> builder)
    {
        builder.ToTable("issue_link");

        builder.HasKey(e => new { e.IssueId, e.TargetType, e.TargetId }).HasName("issue_link_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.TargetType, e.TargetId }, "ix_issue_link_target");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.TargetType)
            .HasColumnName("target_type");

        builder.Property(e => e.TargetId)
            .HasColumnName("target_id");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_link_issue_id_fkey");
    }
}
