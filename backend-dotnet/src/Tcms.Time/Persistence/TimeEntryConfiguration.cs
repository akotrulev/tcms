using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Time.Persistence;

internal sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.ToTable("time_entry");

        builder.HasKey(e => e.Id).HasName("time_entry_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.PeriodId, e.SpentOn }, "ix_time_entry_period");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.SpentOn }, "ix_time_entry_project");

        builder.HasIndex(e => new { e.CompanyId, e.SubjectType, e.SubjectId }, "ix_time_entry_subject");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.PeriodId)
            .HasColumnName("period_id");

        builder.Property(e => e.PersonId)
            .HasColumnName("person_id");

        builder.Property(e => e.SubjectType)
            .HasColumnName("subject_type");

        builder.Property(e => e.SubjectId)
            .HasColumnName("subject_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.SpentOn)
            .HasColumnName("spent_on");

        builder.Property(e => e.Hours)
            .HasColumnName("hours")
            .HasPrecision(5, 2);

        builder.Property(e => e.Note)
            .HasColumnName("note");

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

        builder.HasOne<TimesheetPeriod>().WithMany()
            .HasForeignKey(d => d.PeriodId)
            .HasConstraintName("time_entry_period_id_fkey");
    }
}
