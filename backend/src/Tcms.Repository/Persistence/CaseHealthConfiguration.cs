using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseHealthConfiguration : IEntityTypeConfiguration<CaseHealth>
{
    public void Configure(EntityTypeBuilder<CaseHealth> builder)
    {
        builder.ToTable("case_health");

        builder.HasKey(e => e.CaseId).HasName("case_health_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_never_exec_idx").HasFilter("never_executed");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_outdated_idx").HasFilter("outdated_spec_changed");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_stale_appr_idx").HasFilter("stale_approval");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_stale_autom_idx").HasFilter("stale_automation");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_undecl_autom_idx").HasFilter("undeclared_automation");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_health_unlinked_idx").HasFilter("unlinked");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.OutdatedSpecChanged)
            .HasColumnName("outdated_spec_changed");

        builder.Property(e => e.StaleApproval)
            .HasColumnName("stale_approval");

        builder.Property(e => e.ConditionDrift)
            .HasColumnName("condition_drift");

        builder.Property(e => e.StaleAutomation)
            .HasColumnName("stale_automation");

        builder.Property(e => e.NeverExecuted)
            .HasColumnName("never_executed");

        builder.Property(e => e.LongUnexecuted)
            .HasColumnName("long_unexecuted");

        builder.Property(e => e.Unlinked)
            .HasColumnName("unlinked");

        builder.Property(e => e.FailingRepeatedly)
            .HasColumnName("failing_repeatedly");

        builder.Property(e => e.Orphaned)
            .HasColumnName("orphaned");

        builder.Property(e => e.Incomplete)
            .HasColumnName("incomplete");

        builder.Property(e => e.ComputedAt)
            .HasColumnName("computed_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UndeclaredAutomation)
            .HasColumnName("undeclared_automation");

        builder.Property(e => e.LastStatusKind)
            .HasColumnName("last_status_kind");

        builder.Property(e => e.LastExecutedAt)
            .HasColumnName("last_executed_at");

        builder.Property(e => e.LastReleaseVersion)
            .HasColumnName("last_release_version");

        builder.Property(e => e.LastConfigurationName)
            .HasColumnName("last_configuration_name");
    }
}
