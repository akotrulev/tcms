using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Project.Persistence;

internal sealed class CaseStatusConfiguration : IEntityTypeConfiguration<CaseStatus>
{
    public void Configure(EntityTypeBuilder<CaseStatus> builder)
    {
        builder.ToTable("case_status");

        builder.HasKey(e => e.Id).HasName("case_status_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_status_project_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Color)
            .HasColumnName("color");

        builder.Property(e => e.IsFinal)
            .HasColumnName("is_final")
            .HasDefaultValue(true);

        builder.Property(e => e.CountsAsPass)
            .HasColumnName("counts_as_pass");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.HasOne<Project>().WithMany()
            .HasForeignKey(d => d.ProjectId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("case_status_project_id_fkey");
    }
}
