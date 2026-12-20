using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class SuiteConditionConfiguration : IEntityTypeConfiguration<SuiteCondition>
{
    public void Configure(EntityTypeBuilder<SuiteCondition> builder)
    {
        builder.ToTable("suite_condition");

        builder.HasKey(e => e.Id).HasName("suite_condition_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.SuiteId, e.Kind, e.Position }, "suite_condition_suite_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.SuiteId)
            .HasColumnName("suite_id");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.ConditionId)
            .HasColumnName("condition_id");

        builder.Property(e => e.InlineBody)
            .HasColumnName("inline_body")
            .HasColumnType("jsonb");

        builder.Property(e => e.ParameterBindings)
            .HasColumnName("parameter_bindings")
            .HasColumnType("jsonb");

        builder.HasOne<Condition>().WithMany()
            .HasForeignKey(d => d.ConditionId)
            .HasConstraintName("suite_condition_condition_id_fkey");

        builder.HasOne<Suite>().WithMany()
            .HasForeignKey(d => d.SuiteId)
            .HasConstraintName("suite_condition_suite_id_fkey");
    }
}
