using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleaseCheckConfiguration : IEntityTypeConfiguration<ReleaseCheck>
{
    public void Configure(EntityTypeBuilder<ReleaseCheck> builder)
    {
        builder.ToTable("release_check");

        builder.HasKey(e => e.Id).HasName("release_check_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.IssueId, e.Id }, "ix_release_check_current").IsDescending(false, false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.Id }, "ix_release_check_issue").IsDescending(false, false, true);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Result)
            .HasColumnName("result");

        builder.Property(e => e.Checked)
            .HasColumnName("checked");

        builder.Property(e => e.Note)
            .HasColumnName("note");

        builder.Property(e => e.MovedAt)
            .HasColumnName("moved_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.ByRun)
            .HasColumnName("by_run");

        builder.Property(e => e.FindingId)
            .HasColumnName("finding_id");

        builder.HasOne<ReleaseFinding>().WithMany()
            .HasForeignKey(d => d.FindingId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("release_check_finding_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("release_check_issue_id_fkey");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .HasConstraintName("release_check_release_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("release_check_run_id_fkey");
    }
}
