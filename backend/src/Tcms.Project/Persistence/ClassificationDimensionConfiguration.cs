using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ClassificationDimensionConfiguration : IEntityTypeConfiguration<ClassificationDimension>
{
    public void Configure(EntityTypeBuilder<ClassificationDimension> builder)
    {
        builder.ToTable("classification_dimension");

        builder.HasKey(e => e.Id).HasName("classification_dimension_pkey");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Cardinality)
            .HasColumnName("cardinality");

        builder.Property(e => e.Controlled)
            .HasColumnName("controlled")
            .HasDefaultValue(true);

        builder.Property(e => e.Hierarchical)
            .HasColumnName("hierarchical");

        builder.Property(e => e.Locked)
            .HasColumnName("locked");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.AppliesTo)
            .HasColumnName("applies_to")
            .HasDefaultValueSql("'CASE'::text");

        builder.HasOne<Project>().WithMany()
            .HasForeignKey(d => d.ProjectId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("classification_dimension_project_id_fkey");
    }
}
