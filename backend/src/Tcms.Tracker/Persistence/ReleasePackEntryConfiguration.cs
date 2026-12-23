using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleasePackEntryConfiguration : IEntityTypeConfiguration<ReleasePackEntry>
{
    public void Configure(EntityTypeBuilder<ReleasePackEntry> builder)
    {
        builder.ToTable("release_pack_entry");

        builder.HasKey(e => e.Id).HasName("release_pack_entry_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId }, "ix_release_pack_entry_issue");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.IssueId }, "uq_release_pack_entry").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.Questions)
            .HasColumnName("questions")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.EvidenceOnly)
            .HasColumnName("evidence_only");

        builder.Property(e => e.MaterialVersion)
            .HasColumnName("material_version");

        builder.Property(e => e.WrittenById)
            .HasColumnName("written_by_id");

        builder.Property(e => e.WrittenAt)
            .HasColumnName("written_at");

        builder.Property(e => e.EditedById)
            .HasColumnName("edited_by_id");

        builder.Property(e => e.RedraftRequestedAt)
            .HasColumnName("redraft_requested_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.NoScreen)
            .HasColumnName("no_screen");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("release_pack_entry_issue_id_fkey");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .HasConstraintName("release_pack_entry_release_id_fkey");
    }
}
