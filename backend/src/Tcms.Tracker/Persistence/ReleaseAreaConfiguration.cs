using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleaseAreaConfiguration : IEntityTypeConfiguration<ReleaseArea>
{
    public void Configure(EntityTypeBuilder<ReleaseArea> builder)
    {
        builder.ToTable("release_area");

        builder.HasKey(e => e.Id).HasName("release_area_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ReleaseId, e.AreaId, e.Part }, "uq_release_area")
            .IsUnique()
            .AreNullsDistinct(false);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ReleaseId)
            .HasColumnName("release_id");

        builder.Property(e => e.AreaId)
            .HasColumnName("area_id");

        builder.Property(e => e.Part)
            .HasColumnName("part");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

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

        builder.Property(e => e.TestingStartedAt)
            .HasColumnName("testing_started_at");

        builder.Property(e => e.Note)
            .HasColumnName("note");

        builder.HasOne<Release>().WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .HasConstraintName("release_area_release_id_fkey");
    }
}
