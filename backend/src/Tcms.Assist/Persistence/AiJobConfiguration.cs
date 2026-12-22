using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Assist.Persistence;

internal sealed class AiJobConfiguration : IEntityTypeConfiguration<AiJob>
{
    public void Configure(EntityTypeBuilder<AiJob> builder)
    {
        builder.ToTable("ai_job");

        builder.HasKey(e => e.Id).HasName("ai_job_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.NextAttemptAt }, "ai_job_claim_idx").HasFilter("(status = ANY (ARRAY['PENDING'::text, 'RUNNING'::text]))");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Kind, e.DedupeKey }, "ai_job_dedupe_idx")
            .IsUnique()
            .HasFilter("(status = ANY (ARRAY['PENDING'::text, 'RUNNING'::text]))");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedAt, e.Id }, "ai_job_list_idx").IsDescending(false, false, true, true);

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.ServerAgentTokensMonth }, "ai_job_month_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Kind, e.SubjectId }, "ai_job_subject_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Input)
            .HasColumnName("input")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.DedupeKey)
            .HasColumnName("dedupe_key");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'PENDING'::text");

        builder.Property(e => e.Unattended)
            .HasColumnName("unattended");

        builder.Property(e => e.RequestedBy)
            .HasColumnName("requested_by");

        builder.Property(e => e.Payer)
            .HasColumnName("payer");

        builder.Property(e => e.PaidBy)
            .HasColumnName("paid_by");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.Model)
            .HasColumnName("model");

        builder.Property(e => e.InputTokens)
            .HasColumnName("input_tokens");

        builder.Property(e => e.OutputTokens)
            .HasColumnName("output_tokens");

        builder.Property(e => e.ServerAgentTokensMonth)
            .HasColumnName("server_agent_tokens_month");

        builder.Property(e => e.Attempts)
            .HasColumnName("attempts");

        builder.Property(e => e.NextAttemptAt)
            .HasColumnName("next_attempt_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.LeaseUntil)
            .HasColumnName("lease_until");

        builder.Property(e => e.ErrorCode)
            .HasColumnName("error_code");

        builder.Property(e => e.Summary)
            .HasColumnName("summary");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.StartedAt)
            .HasColumnName("started_at");

        builder.Property(e => e.FinishedAt)
            .HasColumnName("finished_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.SubjectId)
            .HasColumnName("subject_id");

        builder.Property(e => e.SubjectKey)
            .HasColumnName("subject_key");
    }
}
