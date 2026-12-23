using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ClassificationValueConfiguration : IEntityTypeConfiguration<ClassificationValue>
{
    public void Configure(EntityTypeBuilder<ClassificationValue> builder)
    {
        builder.ToTable("classification_value");

        builder.HasKey(e => e.Id).HasName("classification_value_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.DimensionId }, "classification_value_dimension_idx");

        builder.HasIndex(e => e.Path, "classification_value_path_idx").HasMethod("gist");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.DimensionId)
            .HasColumnName("dimension_id");

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        builder.Property(e => e.Path)
            .HasColumnName("path");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Color)
            .HasColumnName("color");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.DeletedAt)
            .HasColumnName("deleted_at");

        builder.HasOne<ClassificationDimension>().WithMany()
            .HasForeignKey(d => d.DimensionId)
            .HasConstraintName("classification_value_dimension_id_fkey");

        builder.HasOne<ClassificationValue>().WithMany()
            .HasForeignKey(d => d.ParentId)
            .HasConstraintName("classification_value_parent_id_fkey");
    }
}
