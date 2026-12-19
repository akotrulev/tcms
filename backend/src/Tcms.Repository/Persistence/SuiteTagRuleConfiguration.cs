using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class SuiteTagRuleConfiguration : IEntityTypeConfiguration<SuiteTagRule>
{
    public void Configure(EntityTypeBuilder<SuiteTagRule> builder)
    {
        builder.ToTable("suite_tag_rule");

        builder.HasKey(e => new { e.CompanyId, e.SuiteId, e.Tag }).HasName("suite_tag_rule_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.Tag }, "suite_tag_rule_tag_idx");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.Tag)
            .HasColumnName("tag");

        builder.HasOne<Suite>().WithMany()
            .HasForeignKey(d => d.SuiteId)
            .HasConstraintName("suite_tag_rule_suite_id_fkey");
    }
}
