using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permission");

        builder.HasKey(e => e.Key).HasName("permission_pkey");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.Area)
            .HasColumnName("area");

        builder.Property(e => e.Description)
            .HasColumnName("description");
    }
}
