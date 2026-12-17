using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseAutomationTagConfiguration : IEntityTypeConfiguration<CaseAutomationTag>
{
    public void Configure(EntityTypeBuilder<CaseAutomationTag> builder)
    {
        builder.ToTable("case_automation_tag");

        builder.HasKey(e => new { e.CaseId, e.Tag }).HasName("case_automation_tag_pkey");

        builder.HasIndex(e => e.Tag, "case_automation_tag_tag_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.Tag)
            .HasColumnName("tag");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("case_automation_tag_case_id_fkey");
    }
}
