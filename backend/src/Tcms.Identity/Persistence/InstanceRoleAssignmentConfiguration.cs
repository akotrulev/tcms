using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class InstanceRoleAssignmentConfiguration : IEntityTypeConfiguration<InstanceRoleAssignment>
{
    public void Configure(EntityTypeBuilder<InstanceRoleAssignment> builder)
    {
        builder.ToTable("instance_role_assignment");

        builder.HasKey(e => e.Id).HasName("instance_role_assignment_pkey");

        builder.HasIndex(e => e.UserId, "instance_role_assignment_user_idx");

        builder.HasIndex(e => new { e.UserId, e.RoleId }, "uq_instance_role_assignment").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.RoleId)
            .HasColumnName("role_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.GrantedBy)
            .HasColumnName("granted_by");

        builder.Property(e => e.GrantedAt)
            .HasColumnName("granted_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.GrantedBy)
            .HasConstraintName("instance_role_assignment_granted_by_fkey");

        builder.HasOne<Role>().WithMany()
            .HasForeignKey(d => d.RoleId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("instance_role_assignment_role_id_fkey");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("instance_role_assignment_user_id_fkey");
    }
}
