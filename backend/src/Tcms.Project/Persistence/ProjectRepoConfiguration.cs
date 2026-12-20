using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class ProjectRepoConfiguration : IEntityTypeConfiguration<ProjectRepo>
{
    public void Configure(EntityTypeBuilder<ProjectRepo> builder)
    {
        builder.ToTable("project_repository");

        builder.HasKey(e => e.Id).HasName("project_repository_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Position }, "ix_project_repository_project");

        builder.HasIndex(e => new { e.CompanyId, e.StackId }, "ix_project_repository_stack");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Name }, "uq_project_repository_name").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Url)
            .HasColumnName("url");

        builder.Property(e => e.DefaultBranch)
            .HasColumnName("default_branch");

        builder.Property(e => e.Subdirectory)
            .HasColumnName("subdirectory")
            .HasDefaultValueSql("'/'::text");

        builder.Property(e => e.BuildCommand)
            .HasColumnName("build_command");

        builder.Property(e => e.Position)
            .HasColumnName("position");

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

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.HasOne<Project>().WithMany()
            .HasForeignKey(d => d.ProjectId)
            .HasConstraintName("project_repository_project_id_fkey");
    }
}
