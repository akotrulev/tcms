using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Documentation.Persistence;

internal sealed class DocSpaceConfiguration : IEntityTypeConfiguration<DocSpace>
{
    public void Configure(EntityTypeBuilder<DocSpace> builder)
    {
        builder.ToTable("doc_space");

        builder.HasKey(e => e.Id).HasName("doc_space_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "doc_space_project_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");
    }
}
