using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssueCaseSuggestionConfiguration : IEntityTypeConfiguration<IssueCaseSuggestion>
{
    public void Configure(EntityTypeBuilder<IssueCaseSuggestion> builder)
    {
        builder.ToTable("issue_case_suggestion");

        builder.HasKey(e => e.Id).HasName("issue_case_suggestion_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.CaseId }, "uq_issue_case_suggestion").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.Reason)
            .HasColumnName("reason");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'PENDING'::text");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.CreatedTokenId)
            .HasColumnName("created_token_id");

        builder.Property(e => e.DecidedAt)
            .HasColumnName("decided_at");

        builder.Property(e => e.DecidedBy)
            .HasColumnName("decided_by");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_case_suggestion_issue_id_fkey");
    }
}
