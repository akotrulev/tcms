using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class PlanScopeItemConfiguration : IEntityTypeConfiguration<PlanScopeItem>
{
    public void Configure(EntityTypeBuilder<PlanScopeItem> builder)
    {
        builder.ToTable("plan_scope_item");

        builder.HasKey(e => e.Id).HasName("plan_scope_item_pkey");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PlanId)
            .HasColumnName("plan_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.SectionName)
            .HasColumnName("section_name");

        builder.Property(e => e.Ordinal)
            .HasColumnName("ordinal");

        builder.Property(e => e.Tag)
            .HasColumnName("tag");

        builder.HasOne<TestPlan>().WithMany()
            .HasForeignKey(d => d.PlanId)
            .HasConstraintName("plan_scope_item_plan_id_fkey");
    }
}
