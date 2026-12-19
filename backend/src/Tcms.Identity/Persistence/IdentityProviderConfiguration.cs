using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class IdentityProviderConfiguration : IEntityTypeConfiguration<IdentityProvider>
{
    public void Configure(EntityTypeBuilder<IdentityProvider> builder)
    {
        builder.ToTable("identity_provider");

        builder.HasKey(e => e.Id).HasName("identity_provider_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.Enabled }, "identity_provider_company_enabled_idx");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_identity_provider_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.DisplayName)
            .HasColumnName("display_name");

        builder.Property(e => e.IssuerUri)
            .HasColumnName("issuer_uri");

        builder.Property(e => e.ClientId)
            .HasColumnName("client_id");

        builder.Property(e => e.ClientSecretEncrypted)
            .HasColumnName("client_secret_encrypted");

        builder.Property(e => e.JitProvisioning)
            .HasColumnName("jit_provisioning");

        builder.Property(e => e.AutoLinkVerifiedEmail)
            .HasColumnName("auto_link_verified_email");

        builder.Property(e => e.GroupClaim)
            .HasColumnName("group_claim");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled");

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

        builder.Property(e => e.BindDn)
            .HasColumnName("bind_dn");

        builder.Property(e => e.BindPasswordEncrypted)
            .HasColumnName("bind_password_encrypted");

        builder.Property(e => e.StartTls)
            .HasColumnName("start_tls");

        builder.Property(e => e.UserSearchBase)
            .HasColumnName("user_search_base");

        builder.Property(e => e.UserSearchFilter)
            .HasColumnName("user_search_filter");

        builder.Property(e => e.UserIdAttribute)
            .HasColumnName("user_id_attribute");

        builder.Property(e => e.EmailAttribute)
            .HasColumnName("email_attribute");

        builder.Property(e => e.DisplayNameAttribute)
            .HasColumnName("display_name_attribute");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.CreatedBy)
            .HasConstraintName("identity_provider_created_by_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UpdatedBy)
            .HasConstraintName("identity_provider_updated_by_fkey");
    }
}
