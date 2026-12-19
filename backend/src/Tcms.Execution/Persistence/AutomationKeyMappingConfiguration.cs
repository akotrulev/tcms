using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class AutomationKeyMappingConfiguration : IEntityTypeConfiguration<AutomationKeyMapping>
{
    public void Configure(EntityTypeBuilder<AutomationKeyMapping> builder)
    {
        builder.ToTable("automation_key_mapping");

        builder.HasKey(e => e.Id).HasName("automation_key_mapping_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.NormalizedTestName }, "uq_automation_mapping").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.NormalizedTestName)
            .HasColumnName("normalized_test_name");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.ConfirmedBy)
            .HasColumnName("confirmed_by");

        builder.Property(e => e.ConfirmedAt)
            .HasColumnName("confirmed_at")
            .HasDefaultValueSql("now()");
    }
}
