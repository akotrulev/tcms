using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Reporting.Persistence;

internal sealed class ReportArtifactConfiguration : IEntityTypeConfiguration<ReportArtifact>
{
    public void Configure(EntityTypeBuilder<ReportArtifact> builder)
    {
        builder.ToTable("report_artifact");

        builder.HasKey(e => e.Id).HasName("report_artifact_pkey");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.DefinitionId)
            .HasColumnName("definition_id");

        builder.Property(e => e.Format)
            .HasColumnName("format");

        builder.Property(e => e.StorageKey)
            .HasColumnName("storage_key");

        builder.Property(e => e.FilterSnapshot)
            .HasColumnName("filter_snapshot")
            .HasColumnType("jsonb");

        builder.Property(e => e.DataWatermark)
            .HasColumnName("data_watermark");

        builder.Property(e => e.GeneratedBy)
            .HasColumnName("generated_by");

        builder.Property(e => e.GeneratedAt)
            .HasColumnName("generated_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<ReportDefinition>().WithMany()
            .HasForeignKey(d => d.DefinitionId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("report_artifact_definition_id_fkey");
    }
}
