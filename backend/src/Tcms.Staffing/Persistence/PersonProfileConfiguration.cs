using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Staffing.Persistence;

internal sealed class PersonProfileConfiguration : IEntityTypeConfiguration<PersonProfile>
{
    public void Configure(EntityTypeBuilder<PersonProfile> builder)
    {
        builder.ToTable("person_profile");

        builder.HasKey(e => e.Id).HasName("person_profile_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.UserId }, "uq_person_profile").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.WeeklyHours)
            .HasColumnName("weekly_hours")
            .HasPrecision(5, 2)
            .HasDefaultValue(40m);

        builder.Property(e => e.JobTitle)
            .HasColumnName("job_title");

        builder.Property(e => e.Location)
            .HasColumnName("location");

        builder.Property(e => e.ExperienceSince)
            .HasColumnName("experience_since");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
