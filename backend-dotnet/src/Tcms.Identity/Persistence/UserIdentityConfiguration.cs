using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class UserIdentityConfiguration : IEntityTypeConfiguration<UserIdentity>
{
    public void Configure(EntityTypeBuilder<UserIdentity> builder)
    {
        builder.ToTable("user_identity");

        builder.HasKey(e => e.Id).HasName("user_identity_pkey");

        builder.HasIndex(e => new { e.ProviderId, e.Subject }, "uq_user_identity_subject").IsUnique();

        builder.HasIndex(e => new { e.CompanyId, e.UserId }, "user_identity_company_user_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.ProviderId)
            .HasColumnName("provider_id");

        builder.Property(e => e.Subject)
            .HasColumnName("subject");

        builder.Property(e => e.EmailAtLink)
            .HasColumnName("email_at_link");

        builder.Property(e => e.LinkedAt)
            .HasColumnName("linked_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.LastLoginAt)
            .HasColumnName("last_login_at");

        builder.HasOne<IdentityProvider>().WithMany()
            .HasForeignKey(d => d.ProviderId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("user_identity_provider_id_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("user_identity_user_id_fkey");
    }
}
