using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class MembershipInvitationConfiguration : IEntityTypeConfiguration<MembershipInvitation>
{
    public void Configure(EntityTypeBuilder<MembershipInvitation> builder)
    {
        builder.ToTable("membership_invitation");

        builder.HasKey(e => e.Id).HasName("membership_invitation_pkey");

        builder.HasIndex(e => e.ExpiresAt, "membership_invitation_expiry_idx").HasFilter("(consumed_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.UserId }, "uq_membership_invitation_outstanding")
            .IsUnique()
            .HasFilter("(consumed_at IS NULL)");

        builder.HasIndex(e => e.TokenHash, "uq_membership_invitation_token").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.TokenHash)
            .HasColumnName("token_hash");

        builder.Property(e => e.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(e => e.ConsumedAt)
            .HasColumnName("consumed_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.CreatedBy)
            .HasConstraintName("membership_invitation_created_by_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("membership_invitation_user_id_fkey");
    }
}
