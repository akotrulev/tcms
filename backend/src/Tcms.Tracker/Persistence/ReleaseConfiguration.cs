using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleaseConfiguration : IEntityTypeConfiguration<Release>
{
    public void Configure(EntityTypeBuilder<Release> builder)
    {
        builder.ToTable("release");

        builder.HasKey(e => e.Id).HasName("release_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.SortKey }, "ix_release_project");

        builder.HasIndex(e => new { e.CompanyId, e.StackId }, "uq_release_open_per_stack")
            .IsUnique()
            .HasFilter("(status = 'OPEN'::text)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Version)
            .HasColumnName("version");

        builder.Property(e => e.SortKey)
            .HasColumnName("sort_key");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.TargetDate)
            .HasColumnName("target_date");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'OPEN'::text");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.CutAt)
            .HasColumnName("cut_at");

        builder.Property(e => e.ClosedAt)
            .HasColumnName("closed_at");

        builder.Property(e => e.CutBy)
            .HasColumnName("cut_by");

        builder.Property(e => e.ProductionAt)
            .HasColumnName("production_at");

        builder.Property(e => e.ProductionBy)
            .HasColumnName("production_by");

        builder.Property(e => e.ClosedBy)
            .HasColumnName("closed_by");

        builder.HasOne<Stack>().WithMany()
            .HasForeignKey(d => d.StackId)
            .HasConstraintName("release_stack_id_fkey");
    }
}
