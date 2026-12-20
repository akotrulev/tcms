using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueDocLinkConfiguration : IEntityTypeConfiguration<IssueDocLink>
{
    public void Configure(EntityTypeBuilder<IssueDocLink> builder)
    {
        builder.ToTable("issue_doc_link");

        builder.HasKey(e => e.Id).HasName("issue_doc_link_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.BlockId }, "ix_issue_doc_link_block");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId }, "ix_issue_doc_link_issue");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.TargetKind)
            .HasColumnName("target_kind");

        builder.Property(e => e.Relationship)
            .HasColumnName("relationship");

        builder.Property(e => e.PageId)
            .HasColumnName("page_id");

        builder.Property(e => e.PageKey)
            .HasColumnName("page_key");

        builder.Property(e => e.PageTitle)
            .HasColumnName("page_title");

        builder.Property(e => e.BlockId)
            .HasColumnName("block_id");

        builder.Property(e => e.BlockExcerpt)
            .HasColumnName("block_excerpt");

        builder.Property(e => e.Stale)
            .HasColumnName("stale");

        builder.Property(e => e.ExternalRepo)
            .HasColumnName("external_repo");

        builder.Property(e => e.ExternalPath)
            .HasColumnName("external_path");

        builder.Property(e => e.ExternalLineStart)
            .HasColumnName("external_line_start");

        builder.Property(e => e.ExternalLineEnd)
            .HasColumnName("external_line_end");

        builder.Property(e => e.ExternalCommitSha)
            .HasColumnName("external_commit_sha");

        builder.Property(e => e.ExternalUrl)
            .HasColumnName("external_url");

        builder.Property(e => e.ExternalProvider)
            .HasColumnName("external_provider");

        builder.Property(e => e.ExternalIssueId)
            .HasColumnName("external_issue_id");

        builder.Property(e => e.ExternalHost)
            .HasColumnName("external_host");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_doc_link_issue_id_fkey");
    }
}
