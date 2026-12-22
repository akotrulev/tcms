using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tenancy.Persistence;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("company");

        builder.HasKey(e => e.Id).HasName("company_pkey");

        builder.HasIndex(e => e.Slug, "uq_company_slug").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.Slug)
            .HasColumnName("slug");

        builder.Property(e => e.DisplayName)
            .HasColumnName("display_name");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'ACTIVE'::text");

        builder.Property(e => e.LogoStorageKey)
            .HasColumnName("logo_storage_key");

        builder.Property(e => e.BrandPrimaryColor)
            .HasColumnName("brand_primary_color");

        builder.Property(e => e.BrandAccentColor)
            .HasColumnName("brand_accent_color");

        builder.Property(e => e.FaviconEmoji)
            .HasColumnName("favicon_emoji");

        builder.Property(e => e.StorageQuotaBytes)
            .HasColumnName("storage_quota_bytes");

        builder.Property(e => e.Settings)
            .HasColumnName("settings")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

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

        builder.Property(e => e.TimeEnabled)
            .HasColumnName("time_enabled");

        builder.Property(e => e.StaffingEnabled)
            .HasColumnName("staffing_enabled");

        builder.Property(e => e.ClientsEnabled)
            .HasColumnName("clients_enabled");

        builder.Property(e => e.BillingEnabled)
            .HasColumnName("billing_enabled");
    }
}
