using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Staffing.Persistence;

internal sealed class AbsenceConfiguration : IEntityTypeConfiguration<Absence>
{
    public void Configure(EntityTypeBuilder<Absence> builder)
    {
        builder.ToTable("absence");

        builder.HasKey(e => e.Id).HasName("absence_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.PersonId, e.StartsOn, e.EndsOn }, "ix_absence_person");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PersonId)
            .HasColumnName("person_id");

        builder.Property(e => e.StartsOn)
            .HasColumnName("starts_on");

        builder.Property(e => e.EndsOn)
            .HasColumnName("ends_on");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.DayFraction)
            .HasColumnName("day_fraction")
            .HasPrecision(3, 2)
            .HasDefaultValue(1.00m);

        builder.Property(e => e.Note)
            .HasColumnName("note");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
