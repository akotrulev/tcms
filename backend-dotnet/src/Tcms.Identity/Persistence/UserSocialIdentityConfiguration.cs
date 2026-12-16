using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class UserSocialIdentityConfiguration : IEntityTypeConfiguration<UserSocialIdentity>
{
    public void Configure(EntityTypeBuilder<UserSocialIdentity> builder)
    {
        builder.ToTable("user_social_identity");

        builder.HasKey(e => e.Id).HasName("user_social_identity_pkey");

        builder.HasIndex(e => new { e.Provider, e.Subject }, "uq_user_social_identity_subject").IsUnique();

        builder.HasIndex(e => new { e.Provider, e.UserId }, "uq_user_social_identity_user").IsUnique();

        builder.HasIndex(e => e.UserId, "user_social_identity_user_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.Subject)
            .HasColumnName("subject");

        builder.Property(e => e.EmailAtLink)
            .HasColumnName("email_at_link");

        builder.Property(e => e.LinkedAt)
            .HasColumnName("linked_at");

        builder.Property(e => e.LastLoginAt)
            .HasColumnName("last_login_at");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("user_social_identity_user_id_fkey");
    }
}
