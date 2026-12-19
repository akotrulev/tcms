using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class TestCaseDraftConfiguration : IEntityTypeConfiguration<TestCaseDraft>
{
    public void Configure(EntityTypeBuilder<TestCaseDraft> builder)
    {
        builder.ToTable("test_case_draft");

        builder.HasKey(e => new { e.CaseId, e.UserId }).HasName("test_case_draft_pkey");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Content)
            .HasColumnName("content")
            .HasColumnType("jsonb");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(d => d.CaseId)
            .HasConstraintName("test_case_draft_case_id_fkey");
    }
}
