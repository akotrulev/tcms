using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tenancy.Persistence;

internal sealed class OutboxEntryConfiguration : IEntityTypeConfiguration<OutboxEntry>
{
    public void Configure(EntityTypeBuilder<OutboxEntry> builder)
    {
        builder.ToTable("outbox");

        builder.HasKey(e => e.Id).HasName("outbox_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.NextAttemptAt }, "outbox_due_idx").HasFilter("(status = 'PENDING'::text)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.AggregateType)
            .HasColumnName("aggregate_type");

        builder.Property(e => e.AggregateId)
            .HasColumnName("aggregate_id");

        builder.Property(e => e.EventType)
            .HasColumnName("event_type");

        builder.Property(e => e.Payload)
            .HasColumnName("payload")
            .HasColumnType("jsonb");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'PENDING'::text");

        builder.Property(e => e.Attempts)
            .HasColumnName("attempts");

        builder.Property(e => e.NextAttemptAt)
            .HasColumnName("next_attempt_at");

        builder.Property(e => e.LastError)
            .HasColumnName("last_error");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Company>().WithMany()
            .HasForeignKey(d => d.CompanyId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("outbox_company_id_fkey");
    }
}
