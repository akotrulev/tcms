using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Time.Persistence;

internal sealed class TimesheetPeriodConfiguration : IEntityTypeConfiguration<TimesheetPeriod>
{
    public void Configure(EntityTypeBuilder<TimesheetPeriod> builder)
    {
        builder.ToTable("timesheet_period");

        builder.HasKey(e => e.Id).HasName("timesheet_period_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.PersonId, e.StartsOn }, "ix_timesheet_period_person").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.StartsOn, e.State }, "ix_timesheet_period_queue");

        builder.HasIndex(e => new { e.CompanyId, e.PersonId, e.StartsOn }, "uq_timesheet_period").IsUnique();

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

        builder.Property(e => e.State)
            .HasColumnName("state")
            .HasDefaultValueSql("'OPEN'::text");

        builder.Property(e => e.SubmittedAt)
            .HasColumnName("submitted_at");

        builder.Property(e => e.DecidedAt)
            .HasColumnName("decided_at");

        builder.Property(e => e.DecidedBy)
            .HasColumnName("decided_by");

        builder.Property(e => e.DecisionNote)
            .HasColumnName("decision_note");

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
