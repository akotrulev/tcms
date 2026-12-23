using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class AiProposalConfiguration : IEntityTypeConfiguration<AiProposal>
{
    public void Configure(EntityTypeBuilder<AiProposal> builder)
    {
        builder.ToTable("ai_proposal");

        builder.HasKey(e => e.Id).HasName("ai_proposal_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "ai_proposal_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedAt }, "ai_proposal_pending_idx")
            .IsDescending(false, false, true)
            .HasFilter("(status = 'PENDING'::text)");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.Status }, "ix_ai_proposal_issue").HasFilter("(issue_id IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Verdict)
            .HasColumnName("verdict");

        builder.Property(e => e.VerdictSource)
            .HasColumnName("verdict_source");

        builder.Property(e => e.Grounding)
            .HasColumnName("grounding")
            .HasColumnType("jsonb");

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

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.Property(e => e.DecidedAt)
            .HasColumnName("decided_at");

        builder.Property(e => e.DecidedBy)
            .HasColumnName("decided_by");

        builder.Property(e => e.DecisionNote)
            .HasColumnName("decision_note");

        builder.Property(e => e.AcceptedCaseId)
            .HasColumnName("accepted_case_id");

        builder.Property(e => e.Verifies)
            .HasColumnName("verifies")
            .HasColumnType("jsonb");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Reason)
            .HasColumnName("reason");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.AcceptedCaseId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("ai_proposal_accepted_case_id_fkey");
    }
}
