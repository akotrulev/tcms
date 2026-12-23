using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RunbookRunConfiguration : IEntityTypeConfiguration<RunbookRun>
{
    public void Configure(EntityTypeBuilder<RunbookRun> builder)
    {
        builder.ToTable("runbook_run");

        builder.HasKey(e => e.Id).HasName("runbook_run_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.AreaId, e.Part, e.Number }, "uq_runbook_run_number")
            .IsUnique()
            .AreNullsDistinct(false);

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.AreaId, e.Part }, "uq_runbook_run_running")
            .IsUnique()
            .HasFilter("(status = 'RUNNING'::text)")
            .AreNullsDistinct(false);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.AreaId)
            .HasColumnName("area_id");

        builder.Property(e => e.Part)
            .HasColumnName("part");

        builder.Property(e => e.Number)
            .HasColumnName("number");

        builder.Property(e => e.Status)
            .HasColumnName("status");

        builder.Property(e => e.StartedBy)
            .HasColumnName("started_by");

        builder.Property(e => e.Assistant)
            .HasColumnName("assistant");

        builder.Property(e => e.Build)
            .HasColumnName("build");

        builder.Property(e => e.Environment)
            .HasColumnName("environment");

        builder.Property(e => e.StartedAt)
            .HasColumnName("started_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.FinishedAt)
            .HasColumnName("finished_at");

        builder.Property(e => e.Deviations)
            .HasColumnName("deviations")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.LeftBehind)
            .HasColumnName("left_behind");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .HasConstraintName("runbook_run_release_id_fkey");
    }
}
