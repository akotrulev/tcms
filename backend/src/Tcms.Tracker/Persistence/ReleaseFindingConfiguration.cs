using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleaseFindingConfiguration : IEntityTypeConfiguration<ReleaseFinding>
{
    public void Configure(EntityTypeBuilder<ReleaseFinding> builder)
    {
        builder.ToTable("release_finding");

        builder.HasKey(e => e.Id).HasName("release_finding_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.FoundInIssueId }, "ix_release_finding_found_in");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId }, "ix_release_finding_issue");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Status, e.Id }, "ix_release_finding_project").IsDescending(false, false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.Status, e.Number }, "ix_release_finding_release");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.CreatedIdempotencyKey }, "uq_release_finding_idempotency")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.Number }, "uq_release_finding_number").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.TestId)
            .HasColumnName("test_id");

        builder.Property(e => e.Number)
            .HasColumnName("number");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Severity)
            .HasColumnName("severity")
            .HasDefaultValueSql("'MEDIUM'::text");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Steps)
            .HasColumnName("steps");

        builder.Property(e => e.Expected)
            .HasColumnName("expected");

        builder.Property(e => e.DecidedBy)
            .HasColumnName("decided_by");

        builder.Property(e => e.Actual)
            .HasColumnName("actual");

        builder.Property(e => e.Environment)
            .HasColumnName("environment");

        builder.Property(e => e.Build)
            .HasColumnName("build");

        builder.Property(e => e.Account)
            .HasColumnName("account");

        builder.Property(e => e.NoFileReason)
            .HasColumnName("no_file_reason");

        builder.Property(e => e.FoundInIssueId)
            .HasColumnName("found_in_issue_id");

        builder.Property(e => e.StillFails)
            .HasColumnName("still_fails");

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.SameAsIssueId)
            .HasColumnName("same_as_issue_id");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'OPEN'::text");

        builder.Property(e => e.Outcome)
            .HasColumnName("outcome");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.VerifiedBy)
            .HasColumnName("verified_by");

        builder.Property(e => e.VerifiedAt)
            .HasColumnName("verified_at");

        builder.Property(e => e.RuledBy)
            .HasColumnName("ruled_by");

        builder.Property(e => e.RuledAt)
            .HasColumnName("ruled_at");

        builder.Property(e => e.CloseReason)
            .HasColumnName("close_reason");

        builder.Property(e => e.CloseNote)
            .HasColumnName("close_note");

        builder.Property(e => e.DuplicateOfId)
            .HasColumnName("duplicate_of_id");

        builder.Property(e => e.ClosedBy)
            .HasColumnName("closed_by");

        builder.Property(e => e.ClosedAt)
            .HasColumnName("closed_at");

        builder.Property(e => e.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(1);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.ByToken)
            .HasColumnName("by_token");

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.HasOne<ReleaseFinding>().WithMany()
            .HasForeignKey(d => d.DuplicateOfId)
            .HasConstraintName("release_finding_duplicate_of_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.FoundInIssueId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("release_finding_found_in_issue_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("release_finding_issue_id_fkey");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .HasConstraintName("release_finding_release_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("release_finding_run_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.SameAsIssueId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("release_finding_same_as_issue_id_fkey");

        builder.HasOne<Stack>().WithMany()
            .HasForeignKey(d => d.StackId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("release_finding_stack_id_fkey");

        builder.HasOne<RunbookTest>().WithMany()
            .HasForeignKey(d => d.TestId)
            .HasConstraintName("release_finding_test_id_fkey");
    }
}
