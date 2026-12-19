using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseConditionConfiguration : IEntityTypeConfiguration<CaseCondition>
{
    public void Configure(EntityTypeBuilder<CaseCondition> builder)
    {
        builder.ToTable("case_condition");

        builder.HasKey(e => e.Id).HasName("case_condition_pkey");

        builder.HasIndex(e => new { e.CaseId, e.Kind, e.Position }, "case_condition_case_idx");

        builder.HasIndex(e => e.ConditionId, "case_condition_condition_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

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

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("case_condition_case_id_fkey");

        builder.HasOne<Condition>().WithMany()
            .HasForeignKey(d => d.ConditionId)
            .HasConstraintName("case_condition_condition_id_fkey");
    }
}
