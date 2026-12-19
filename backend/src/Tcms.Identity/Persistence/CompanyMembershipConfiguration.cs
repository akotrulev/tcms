using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class CompanyMembershipConfiguration : IEntityTypeConfiguration<CompanyMembership>
{
    public void Configure(EntityTypeBuilder<CompanyMembership> builder)
    {
        builder.ToTable("company_membership");

        builder.HasKey(e => new { e.CompanyId, e.UserId }).HasName("company_membership_pkey");

        builder.HasIndex(e => e.UserId, "company_membership_user_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.DisplayName)
            .HasColumnName("display_name");

        builder.Property(e => e.AvatarUrl)
            .HasColumnName("avatar_url");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'INVITED'::text");

        builder.Property(e => e.InvitedBy)
            .HasColumnName("invited_by");

        builder.Property(e => e.InvitedAt)
            .HasColumnName("invited_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.AcceptedAt)
            .HasColumnName("accepted_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.InvitedBy)
            .HasConstraintName("company_membership_invited_by_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("company_membership_user_id_fkey");
    }
}
