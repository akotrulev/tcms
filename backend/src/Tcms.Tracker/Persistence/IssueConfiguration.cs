using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueConfiguration : IEntityTypeConfiguration<Issue>
{
    public void Configure(EntityTypeBuilder<Issue> builder)
    {
        builder.ToTable("issue");

        builder.HasKey(e => e.Id).HasName("issue_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "issue_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.AssigneeId }, "ix_issue_assignee").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ParentId }, "ix_issue_parent").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.KeySeq }, "ix_issue_project_seq");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.StatusId }, "ix_issue_project_status").HasFilter("(deleted_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Rank }, "ix_issue_rank");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.ReleaseId }, "ix_issue_release");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.StackId }, "ix_issue_stack");

        builder.HasIndex(e => new { e.CompanyId, e.IssueKey }, "uq_issue_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.KeySeq)
            .HasColumnName("key_seq");

        builder.Property(e => e.IssueKey)
            .HasColumnName("issue_key");

        builder.Property(e => e.TypeId)
            .HasColumnName("type_id");

        builder.Property(e => e.StatusId)
            .HasColumnName("status_id");

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.AcceptanceCriteria)
            .HasColumnName("acceptance_criteria")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.Priority)
            .HasColumnName("priority")
            .HasDefaultValueSql("'MEDIUM'::text");

        builder.Property(e => e.EstimateHours)
            .HasColumnName("estimate_hours")
            .HasPrecision(8, 2);

        builder.Property(e => e.StartDate)
            .HasColumnName("start_date");

        builder.Property(e => e.TargetDate)
            .HasColumnName("target_date");

        builder.Property(e => e.DueDate)
            .HasColumnName("due_date");

        builder.Property(e => e.AssigneeId)
            .HasColumnName("assignee_id");

        builder.Property(e => e.ReporterId)
            .HasColumnName("reporter_id");

        builder.Property(e => e.StatusEnteredAt)
            .HasColumnName("status_entered_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.DoneAt)
            .HasColumnName("done_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.DeletedAt)
            .HasColumnName("deleted_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.Property(e => e.Rank)
            .HasColumnName("rank");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.AgentEligible)
            .HasColumnName("agent_eligible");

        builder.Property(e => e.PrUrl)
            .HasColumnName("pr_url");

        builder.Property(e => e.BlockedFromStatusId)
            .HasColumnName("blocked_from_status_id");

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.ReleaseIncludedAt)
            .HasColumnName("release_included_at");

        builder.Property(e => e.BlockedAt)
            .HasColumnName("blocked_at");

        builder.Property(e => e.BlockedReason)
            .HasColumnName("blocked_reason");

        builder.Property(e => e.BlockedBy)
            .HasColumnName("blocked_by");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.BlockedFromStatusId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("issue_blocked_from_status_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.ParentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("issue_parent_id_fkey");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("issue_release_id_fkey");

        builder.HasOne<Stack>().WithMany()
            .HasForeignKey(d => d.StackId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("issue_stack_id_fkey");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.StatusId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("issue_status_id_fkey");

        builder.HasOne<IssueType>().WithMany()
            .HasForeignKey(d => d.TypeId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("issue_type_id_fkey");
    }
}
