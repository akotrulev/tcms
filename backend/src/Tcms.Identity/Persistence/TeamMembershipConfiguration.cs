using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class TeamMembershipConfiguration : IEntityTypeConfiguration<TeamMembership>
{
    public void Configure(EntityTypeBuilder<TeamMembership> builder)
    {
        builder.ToTable("team_membership");

        builder.HasKey(e => new { e.TeamId, e.UserId }).HasName("team_membership_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.UserId }, "team_membership_user_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.TeamId)
            .HasColumnName("team_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.IsLead)
            .HasColumnName("is_lead");

        builder.Property(e => e.JoinedAt)
            .HasColumnName("joined_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Team>().WithMany()
            .HasForeignKey(d => d.TeamId)
            .HasConstraintName("team_membership_team_id_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("team_membership_user_id_fkey");
    }
}
