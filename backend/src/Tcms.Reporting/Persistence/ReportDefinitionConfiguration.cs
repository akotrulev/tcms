using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Reporting.Persistence;

internal sealed class ReportDefinitionConfiguration : IEntityTypeConfiguration<ReportDefinition>
{
    public void Configure(EntityTypeBuilder<ReportDefinition> builder)
    {
        builder.ToTable("report_definition");

        builder.HasKey(e => e.Id).HasName("report_definition_pkey");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Type)
            .HasColumnName("type");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Parameters)
            .HasColumnName("parameters")
            .HasDefaultValueSql("'{}'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.ScheduleCron)
            .HasColumnName("schedule_cron");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

        builder.Property(e => e.SharedWithTeamId)
            .HasColumnName("shared_with_team_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");
    }
}
