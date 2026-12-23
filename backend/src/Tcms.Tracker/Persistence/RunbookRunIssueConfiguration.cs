using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookRunIssueConfiguration : IEntityTypeConfiguration<RunbookRunIssue>
{
    public void Configure(EntityTypeBuilder<RunbookRunIssue> builder)
    {
        builder.ToTable("runbook_run_issue");

        builder.HasKey(e => e.Id).HasName("runbook_run_issue_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.Id }, "ix_runbook_run_issue_issue").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.RunId, e.IssueId }, "uq_runbook_run_issue").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Result)
            .HasColumnName("result");

        builder.Property(e => e.Checked)
            .HasColumnName("checked");

        builder.Property(e => e.Note)
            .HasColumnName("note");

        builder.Property(e => e.Waiting)
            .HasColumnName("waiting");

        builder.Property(e => e.CheckId)
            .HasColumnName("check_id");

        builder.Property(e => e.NotRun)
            .HasColumnName("not_run")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.HasOne<ReleaseCheck>().WithMany()
            .HasForeignKey(d => d.CheckId)
            .HasConstraintName("runbook_run_issue_check_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("runbook_run_issue_issue_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("runbook_run_issue_run_id_fkey");
    }
}
