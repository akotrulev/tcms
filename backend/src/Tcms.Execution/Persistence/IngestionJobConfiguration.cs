using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class IngestionJobConfiguration : IEntityTypeConfiguration<IngestionJob>
{
    public void Configure(EntityTypeBuilder<IngestionJob> builder)
    {
        builder.ToTable("ingestion_job");

        builder.HasKey(e => e.Id).HasName("ingestion_job_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IdempotencyKey }, "ingestion_job_completed_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(status = 'COMPLETED'::text)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.Format)
            .HasColumnName("format");

        builder.Property(e => e.IdempotencyKey)
            .HasColumnName("idempotency_key");

        builder.Property(e => e.RawPayload)
            .HasColumnName("raw_payload")
            .HasColumnType("jsonb");

        builder.Property(e => e.RawStorageKey)
            .HasColumnName("raw_storage_key");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'PENDING'::text");

        builder.Property(e => e.MatchedCount)
            .HasColumnName("matched_count");

        builder.Property(e => e.UnmatchedCount)
            .HasColumnName("unmatched_count");

        builder.Property(e => e.Error)
            .HasColumnName("error");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<TestRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("ingestion_job_run_id_fkey");
    }
}
