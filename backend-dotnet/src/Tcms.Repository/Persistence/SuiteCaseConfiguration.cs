using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class SuiteCaseConfiguration : IEntityTypeConfiguration<SuiteCase>
{
    public void Configure(EntityTypeBuilder<SuiteCase> builder)
    {
        builder.ToTable("suite_case");

        builder.HasKey(e => new { e.CompanyId, e.SuiteId, e.CaseId }).HasName("suite_case_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.CaseId }, "suite_case_case_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.AddedAt)
            .HasColumnName("added_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.AddedBy)
            .HasColumnName("added_by");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("suite_case_case_id_fkey");

        builder.HasOne<Suite>().WithMany()
            .HasForeignKey(d => d.SuiteId)
            .HasConstraintName("suite_case_suite_id_fkey");
    }
}
