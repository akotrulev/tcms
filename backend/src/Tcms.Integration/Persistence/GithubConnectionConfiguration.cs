using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class GithubConnectionConfiguration : IEntityTypeConfiguration<GithubConnection>
{
    public void Configure(EntityTypeBuilder<GithubConnection> builder)
    {
        builder.ToTable("github_connection");

        builder.HasKey(e => e.Id).HasName("github_connection_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RepositoryId }, "uq_github_connection_repository").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.RepositoryId)
            .HasColumnName("repository_id");

        builder.Property(e => e.Secret)
            .HasColumnName("secret");

        builder.Property(e => e.RepositoryFullName)
            .HasColumnName("repository_full_name");

        builder.Property(e => e.LastDeliveryAt)
            .HasColumnName("last_delivery_at");

        builder.Property(e => e.LastRefusedAt)
            .HasColumnName("last_refused_at");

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
    }
}
