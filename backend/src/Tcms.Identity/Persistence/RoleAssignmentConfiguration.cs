using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class RoleAssignmentConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    public void Configure(EntityTypeBuilder<RoleAssignment> builder)
    {
        builder.ToTable("role_assignment");

        builder.HasKey(e => e.Id).HasName("role_assignment_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.TeamId, e.ProjectId }, "role_assignment_team_idx");

        builder.HasIndex(e => new { e.CompanyId, e.UserId, e.ProjectId }, "role_assignment_user_idx");

        builder.HasIndex(e => new { e.CompanyId, e.RoleId, e.TeamId, e.ProjectId }, "uq_role_assignment_team")
            .IsUnique()
            .HasFilter("(team_id IS NOT NULL)")
            .AreNullsDistinct(false);

        builder.HasIndex(e => new { e.CompanyId, e.RoleId, e.UserId, e.ProjectId }, "uq_role_assignment_user")
            .IsUnique()
            .HasFilter("(user_id IS NOT NULL)")
            .AreNullsDistinct(false);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RoleId)
            .HasColumnName("role_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.TeamId)
            .HasColumnName("team_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.GrantedBy)
            .HasColumnName("granted_by");

        builder.Property(e => e.GrantedAt)
            .HasColumnName("granted_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.GrantedBy)
            .HasConstraintName("role_assignment_granted_by_fkey");

        builder.HasOne<Role>().WithMany()
            .HasForeignKey(d => d.RoleId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("role_assignment_role_id_fkey");

        builder.HasOne<Team>().WithMany()
            .HasForeignKey(d => d.TeamId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("role_assignment_team_id_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .HasConstraintName("role_assignment_user_id_fkey");
    }
}
