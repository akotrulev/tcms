using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class TrackerBindingConfiguration : IEntityTypeConfiguration<TrackerBinding>
{
    public void Configure(EntityTypeBuilder<TrackerBinding> builder)
    {
        builder.ToTable("tracker_binding");

        builder.HasKey(e => e.Id).HasName("tracker_binding_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "tracker_binding_default_idx")
            .IsUnique()
            .HasFilter("is_default");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "tracker_binding_project_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Provider, e.BaseUrl, e.ExternalProject }, "tracker_binding_target_idx").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.BaseUrl)
            .HasColumnName("base_url");

        builder.Property(e => e.ExternalProject)
            .HasColumnName("external_project");

        builder.Property(e => e.Config)
            .HasColumnName("config")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.IsDefault)
            .HasColumnName("is_default");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled")
            .HasDefaultValue(true);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
