using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseClassificationConfiguration : IEntityTypeConfiguration<CaseClassification>
{
    public void Configure(EntityTypeBuilder<CaseClassification> builder)
    {
        builder.ToTable("case_classification");

        builder.HasKey(e => new { e.CaseId, e.ValueId }).HasName("case_classification_pkey");

        builder.HasIndex(e => new { e.CaseId, e.DimensionId }, "case_classification_dim_idx");

        builder.HasIndex(e => e.ValueId, "case_classification_value_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.ValueId)
            .HasColumnName("value_id");

        builder.Property(e => e.DimensionId)
            .HasColumnName("dimension_id");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("case_classification_case_id_fkey");
    }
}
