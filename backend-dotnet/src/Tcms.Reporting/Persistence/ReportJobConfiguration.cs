using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Reporting.Persistence;

internal sealed class ReportJobConfiguration : IEntityTypeConfiguration<ReportJob>
{
    public void Configure(EntityTypeBuilder<ReportJob> builder)
    {
        builder.ToTable("report_job");

        builder.HasKey(e => e.Id).HasName("report_job_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.Status, e.RequestedAt }, "ix_report_job_claim");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedIdempotencyKey }, "report_job_created_idempotency_key_idx")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.DefinitionId)
            .HasColumnName("definition_id");

        builder.Property(e => e.Type)
            .HasColumnName("type");

        builder.Property(e => e.Format)
            .HasColumnName("format");

        builder.Property(e => e.Parameters)
            .HasColumnName("parameters")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.Status)
            .HasColumnName("status");

        builder.Property(e => e.ArtifactId)
            .HasColumnName("artifact_id");

        builder.Property(e => e.ModelArtifactId)
            .HasColumnName("model_artifact_id");

        builder.Property(e => e.Error)
            .HasColumnName("error");

        builder.Property(e => e.Attempts)
            .HasColumnName("attempts");

        builder.Property(e => e.RequestedBy)
            .HasColumnName("requested_by");

        builder.Property(e => e.RequestedAt)
            .HasColumnName("requested_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.StartedAt)
            .HasColumnName("started_at");

        builder.Property(e => e.FinishedAt)
            .HasColumnName("finished_at");

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");

        builder.HasOne<ReportArtifact>().WithMany()
            .HasForeignKey(d => d.ArtifactId)
            .HasConstraintName("report_job_artifact_id_fkey");

        builder.HasOne<ReportDefinition>().WithMany()
            .HasForeignKey(d => d.DefinitionId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("report_job_definition_id_fkey");

        builder.HasOne<ReportArtifact>().WithMany()
            .HasForeignKey(d => d.ModelArtifactId)
            .HasConstraintName("report_job_model_artifact_id_fkey");
    }
}
