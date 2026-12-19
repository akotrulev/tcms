using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("notification_delivery");

        builder.HasKey(e => e.Id).HasName("notification_delivery_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ChannelId, e.CreatedAt }, "notification_delivery_channel_idx").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.ChannelId, e.EventId }, "uq_notification_delivery").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ChannelId)
            .HasColumnName("channel_id");

        builder.Property(e => e.EventId)
            .HasColumnName("event_id");

        builder.Property(e => e.EventType)
            .HasColumnName("event_type");

        builder.Property(e => e.Status)
            .HasColumnName("status");

        builder.Property(e => e.Attempt)
            .HasColumnName("attempt");

        builder.Property(e => e.Error)
            .HasColumnName("error");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at");

        builder.HasOne<NotificationChannel>().WithMany()
            .HasForeignKey(d => d.ChannelId)
            .HasConstraintName("notification_delivery_channel_id_fkey");
    }
}
