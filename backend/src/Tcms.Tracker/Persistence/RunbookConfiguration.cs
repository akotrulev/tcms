using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookConfiguration : IEntityTypeConfiguration<Runbook>
{
    public void Configure(EntityTypeBuilder<Runbook> builder)
    {
        builder.ToTable("runbook");

        builder.HasKey(e => e.Id).HasName("runbook_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.AreaId }, "uq_runbook_area")
            .IsUnique()
            .AreNullsDistinct(false);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.AreaId)
            .HasColumnName("area_id");

        builder.Property(e => e.NotesRevisionId)
            .HasColumnName("notes_revision_id");

        builder.Property(e => e.NextTestNumber)
            .HasColumnName("next_test_number")
            .HasDefaultValue(1);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");
    }
}
