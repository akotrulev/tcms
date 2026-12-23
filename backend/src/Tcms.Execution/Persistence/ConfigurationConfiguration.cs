using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class ConfigurationConfiguration : IEntityTypeConfiguration<Configuration>
{
    public void Configure(EntityTypeBuilder<Configuration> builder)
    {
        builder.ToTable("configuration");

        builder.HasKey(e => e.Id).HasName("configuration_pkey");

        builder.HasIndex(e => e.ProjectId, "configuration_default_idx")
            .IsUnique()
            .HasFilter("is_default");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "configuration_project_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Attributes)
            .HasColumnName("attributes")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.IsDefault)
            .HasColumnName("is_default");
    }
}
