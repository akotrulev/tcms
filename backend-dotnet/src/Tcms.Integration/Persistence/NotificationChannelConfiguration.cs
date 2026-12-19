using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class NotificationChannelConfiguration : IEntityTypeConfiguration<NotificationChannel>
{
    public void Configure(EntityTypeBuilder<NotificationChannel> builder)
    {
        builder.ToTable("notification_channel");

        builder.HasKey(e => e.Id).HasName("notification_channel_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "notification_channel_project_idx");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Name }, "uq_notification_channel_name").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled");

        builder.Property(e => e.Config)
            .HasColumnName("config")
            .HasColumnType("jsonb");

        builder.Property(e => e.Secret)
            .HasColumnName("secret");

        builder.Property(e => e.SecretHint)
            .HasColumnName("secret_hint");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
