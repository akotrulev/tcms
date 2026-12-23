using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Work.Persistence;

internal sealed class ProjectDigestConfiguration : IEntityTypeConfiguration<ProjectDigest>
{
    public void Configure(EntityTypeBuilder<ProjectDigest> builder)
    {
        builder.ToTable("project_digest");

        builder.HasKey(e => e.Id).HasName("project_digest_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "uq_project_digest_project").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.PeriodFrom)
            .HasColumnName("period_from");

        builder.Property(e => e.PeriodTo)
            .HasColumnName("period_to");

        builder.Property(e => e.Payer)
            .HasColumnName("payer");

        builder.Property(e => e.WrittenAt)
            .HasColumnName("written_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.WrittenBy)
            .HasColumnName("written_by");
    }
}
