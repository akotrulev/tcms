using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("app_user");

        builder.HasKey(e => e.Id).HasName("app_user_pkey");

        builder.HasIndex(e => e.Email, "uq_app_user_email").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.Email)
            .HasColumnName("email")
            .HasColumnType("citext");

        builder.Property(e => e.CanonicalName)
            .HasColumnName("canonical_name");

        builder.Property(e => e.PasswordHash)
            .HasColumnName("password_hash");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'INVITED'::text");

        builder.Property(e => e.Locale)
            .HasColumnName("locale")
            .HasDefaultValueSql("'en'::text");

        builder.Property(e => e.Timezone)
            .HasColumnName("timezone")
            .HasDefaultValueSql("'UTC'::text");

        builder.Property(e => e.LastLoginAt)
            .HasColumnName("last_login_at");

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

        builder.Property(e => e.PermissionVersion)
            .HasColumnName("permission_version");

        builder.Property(e => e.Kind)
            .HasColumnName("kind")
            .HasDefaultValueSql("'PERSON'::text");
    }
}
