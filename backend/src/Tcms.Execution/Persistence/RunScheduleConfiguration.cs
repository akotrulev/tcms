using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class RunScheduleConfiguration : IEntityTypeConfiguration<RunSchedule>
{
    public void Configure(EntityTypeBuilder<RunSchedule> builder)
    {
        builder.ToTable("run_schedule");

        builder.HasKey(e => e.Id).HasName("run_schedule_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.NextFireAt }, "run_schedule_due_idx").HasFilter("enabled");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "run_schedule_project_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.CronExpression)
            .HasColumnName("cron_expression");

        builder.Property(e => e.ZoneId)
            .HasColumnName("zone_id");

        builder.Property(e => e.ScopeRequest)
            .HasColumnName("scope_request")
            .HasColumnType("jsonb");

        builder.Property(e => e.ConfigurationId)
            .HasColumnName("configuration_id");

        builder.Property(e => e.AssigneeId)
            .HasColumnName("assignee_id");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled")
            .HasDefaultValue(true);

        builder.Property(e => e.NextFireAt)
            .HasColumnName("next_fire_at");

        builder.Property(e => e.LastFiredAt)
            .HasColumnName("last_fired_at");

        builder.Property(e => e.LastRunId)
            .HasColumnName("last_run_id");

        builder.Property(e => e.LastFireError)
            .HasColumnName("last_fire_error");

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

        builder.HasOne<Configuration>().WithMany()
            .HasForeignKey(d => d.ConfigurationId)
            .HasConstraintName("run_schedule_configuration_id_fkey");

        builder.HasOne<TestRun>().WithMany()
            .HasForeignKey(d => d.LastRunId)
            .HasConstraintName("run_schedule_last_run_id_fkey");
    }
}
