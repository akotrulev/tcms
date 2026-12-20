using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ImportDroppedFieldConfiguration : IEntityTypeConfiguration<ImportDroppedField>
{
    public void Configure(EntityTypeBuilder<ImportDroppedField> builder)
    {
        builder.ToTable("import_dropped_field");

        builder.HasKey(e => e.Id).HasName("import_dropped_field_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ImportRunId, e.Position }, "ix_import_dropped_field_run");

        builder.HasIndex(e => new { e.ImportRunId, e.FieldName }, "uq_import_dropped_field").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ImportRunId)
            .HasColumnName("import_run_id");

        builder.Property(e => e.FieldName)
            .HasColumnName("field_name");

        builder.Property(e => e.FieldType)
            .HasColumnName("field_type");

        builder.Property(e => e.ValueCount)
            .HasColumnName("value_count");

        builder.Property(e => e.Reason)
            .HasColumnName("reason");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.HasOne<ImportRun>().WithMany()
            .HasForeignKey(d => d.ImportRunId)
            .HasConstraintName("import_dropped_field_import_run_id_fkey");
    }
}
