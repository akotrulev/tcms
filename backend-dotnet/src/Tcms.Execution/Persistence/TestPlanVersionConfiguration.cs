using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class TestPlanVersionConfiguration : IEntityTypeConfiguration<TestPlanVersion>
{
    public void Configure(EntityTypeBuilder<TestPlanVersion> builder)
    {
        builder.ToTable("test_plan_version");

        builder.HasKey(e => e.Id).HasName("test_plan_version_pkey");

        builder.HasIndex(e => new { e.PlanId, e.VersionNo }, "uq_plan_version").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PlanId)
            .HasColumnName("plan_id");

        builder.Property(e => e.VersionNo)
            .HasColumnName("version_no");

        builder.Property(e => e.Snapshot)
            .HasColumnName("snapshot")
            .HasColumnType("jsonb");

        builder.Property(e => e.ContentHash)
            .HasColumnName("content_hash");

        builder.Property(e => e.ChangeComment)
            .HasColumnName("change_comment");

        builder.Property(e => e.Pinned)
            .HasColumnName("pinned");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<TestPlan>().WithMany()
            .HasForeignKey(d => d.PlanId)
            .HasConstraintName("test_plan_version_plan_id_fkey");
    }
}
