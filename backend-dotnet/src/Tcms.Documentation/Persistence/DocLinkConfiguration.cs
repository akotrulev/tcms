using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class DocLinkConfiguration : IEntityTypeConfiguration<DocLink>
{
    public void Configure(EntityTypeBuilder<DocLink> builder)
    {
        builder.ToTable("doc_link");

        builder.HasKey(e => e.Id).HasName("doc_link_pkey");

        builder.HasIndex(e => new { e.SourceType, e.SourceId }, "doc_link_source_idx");

        builder.HasIndex(e => e.TargetBlockId, "doc_link_target_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.SourceType)
            .HasColumnName("source_type");

        builder.Property(e => e.SourceId)
            .HasColumnName("source_id");

        builder.Property(e => e.TargetKind)
            .HasColumnName("target_kind");

        builder.Property(e => e.TargetBlockId)
            .HasColumnName("target_block_id");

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

        builder.Property(e => e.Relationship)
            .HasColumnName("relationship")
            .HasDefaultValueSql("'VERIFIES'::text");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.ExternalProvider)
            .HasColumnName("external_provider");

        builder.Property(e => e.ExternalIssueId)
            .HasColumnName("external_issue_id");

        builder.Property(e => e.ExternalHost)
            .HasColumnName("external_host");

        builder.HasOne<DocBlock>().WithMany()
            .HasForeignKey(d => d.TargetBlockId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("doc_link_target_block_id_fkey");
    }
}
