using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("project");

        builder.HasKey(e => e.Id).HasName("project_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ClientId }, "ix_project_client");

        builder.HasIndex(e => new { e.CompanyId, e.Key }, "uq_project_key").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Key)
            .HasColumnName("key");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.ArchivedAt)
            .HasColumnName("archived_at");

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

        builder.Property(e => e.ClientId)
            .HasColumnName("client_id");

        builder.Property(e => e.Color)
            .HasColumnName("color");

        builder.Property(e => e.AiShareFrom)
            .HasColumnName("ai_share_from")
            .HasDefaultValueSql("CURRENT_DATE");
    }
}
