using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueCommentConfiguration : IEntityTypeConfiguration<IssueComment>
{
    public void Configure(EntityTypeBuilder<IssueComment> builder)
    {
        builder.ToTable("issue_comment");

        builder.HasKey(e => e.Id).HasName("issue_comment_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.CreatedAt }, "ix_issue_comment_issue");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.EditedAt)
            .HasColumnName("edited_at");

        builder.Property(e => e.ExternalAuthor)
            .HasColumnName("external_author");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_comment_issue_id_fkey");
    }
}
