using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class TrackerIdentityConfiguration : IEntityTypeConfiguration<TrackerIdentity>
{
    public void Configure(EntityTypeBuilder<TrackerIdentity> builder)
    {
        builder.ToTable("tracker_identity");

        builder.HasKey(e => e.Id).HasName("tracker_identity_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.UserId, e.Provider, e.BaseUrl }, "tracker_identity_host_idx").IsUnique();

        builder.HasIndex(e => new { e.CompanyId, e.UserId }, "tracker_identity_user_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.BaseUrl)
            .HasColumnName("base_url");

        builder.Property(e => e.AuthMethod)
            .HasColumnName("auth_method")
            .HasDefaultValueSql("'PAT'::text");

        builder.Property(e => e.Secret)
            .HasColumnName("secret");

        builder.Property(e => e.SecretHint)
            .HasColumnName("secret_hint");

        builder.Property(e => e.AccountId)
            .HasColumnName("account_id");

        builder.Property(e => e.RefreshToken)
            .HasColumnName("refresh_token");

        builder.Property(e => e.Scopes)
            .HasColumnName("scopes");

        builder.Property(e => e.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(e => e.LastError)
            .HasColumnName("last_error");

        builder.Property(e => e.LastCheckedAt)
            .HasColumnName("last_checked_at");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled")
            .HasDefaultValue(true);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
