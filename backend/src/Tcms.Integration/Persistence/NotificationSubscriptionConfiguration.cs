using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class NotificationSubscriptionConfiguration : IEntityTypeConfiguration<NotificationSubscription>
{
    public void Configure(EntityTypeBuilder<NotificationSubscription> builder)
    {
        builder.ToTable("notification_subscription");

        builder.HasKey(e => e.Id).HasName("notification_subscription_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ChannelId }, "notification_subscription_channel_idx");

        builder.HasIndex(e => new { e.CompanyId, e.EventType }, "notification_subscription_event_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ChannelId, e.EventType }, "uq_notification_subscription").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ChannelId)
            .HasColumnName("channel_id");

        builder.Property(e => e.EventType)
            .HasColumnName("event_type");

        builder.Property(e => e.MinFailures)
            .HasColumnName("min_failures");

        builder.HasOne<NotificationChannel>().WithMany()
            .HasForeignKey(d => d.ChannelId)
            .HasConstraintName("notification_subscription_channel_id_fkey");
    }
}
