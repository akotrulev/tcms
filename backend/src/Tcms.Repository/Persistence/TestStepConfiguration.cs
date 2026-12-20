using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class TestStepConfiguration : IEntityTypeConfiguration<TestStep>
{
    public void Configure(EntityTypeBuilder<TestStep> builder)
    {
        builder.ToTable("test_step");

        builder.HasKey(e => e.Id).HasName("test_step_pkey");

        builder.HasIndex(e => new { e.CaseId, e.Position }, "test_step_case_idx");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.Keyword)
            .HasColumnName("keyword");

        builder.Property(e => e.Action)
            .HasColumnName("action");

        builder.Property(e => e.TestData)
            .HasColumnName("test_data");

        builder.Property(e => e.ExpectedResult)
            .HasColumnName("expected_result");

        builder.Property(e => e.Docstring)
            .HasColumnName("docstring");

        builder.Property(e => e.Datatable)
            .HasColumnName("datatable")
            .HasColumnType("jsonb");

        builder.Property(e => e.SharedStepId)
            .HasColumnName("shared_step_id");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("test_step_case_id_fkey");
    }
}
