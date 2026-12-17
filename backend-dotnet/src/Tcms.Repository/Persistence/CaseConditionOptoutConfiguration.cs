using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseConditionOptoutConfiguration : IEntityTypeConfiguration<CaseConditionOptout>
{
    public void Configure(EntityTypeBuilder<CaseConditionOptout> builder)
    {
        builder.ToTable("case_condition_optout");

        builder.HasKey(e => new { e.CaseId, e.SuiteConditionId }).HasName("case_condition_optout_pkey");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.SuiteConditionId)
            .HasColumnName("suite_condition_id");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("case_condition_optout_case_id_fkey");

        builder.HasOne<SuiteCondition>().WithMany()
            .HasForeignKey(d => d.SuiteConditionId)
            .HasConstraintName("case_condition_optout_suite_condition_id_fkey");
    }
}
