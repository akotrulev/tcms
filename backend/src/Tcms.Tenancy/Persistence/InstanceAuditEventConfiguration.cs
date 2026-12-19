using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tenancy.Persistence;

internal sealed class InstanceAuditEventConfiguration : IEntityTypeConfiguration<InstanceAuditEvent>
{
    public void Configure(EntityTypeBuilder<InstanceAuditEvent> builder)
    {
        builder.ToTable("instance_audit_event");

        builder.HasKey(e => e.Id).HasName("instance_audit_event_pkey");

        builder.HasIndex(e => new { e.ActorUserId, e.OccurredAt }, "instance_audit_event_actor_idx").IsDescending(false, true);

        builder.HasIndex(e => new { e.CompanyId, e.OccurredAt }, "instance_audit_event_company_idx").IsDescending(false, true);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.ActorUserId)
            .HasColumnName("actor_user_id");

        builder.Property(e => e.Action)
            .HasColumnName("action");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.TargetType)
            .HasColumnName("target_type");

        builder.Property(e => e.TargetIds)
            .HasColumnName("target_ids");

        builder.Property(e => e.Changes)
            .HasColumnName("changes")
            .HasColumnType("jsonb");

        builder.Property(e => e.Ip)
            .HasColumnName("ip");

        builder.Property(e => e.UserAgent)
            .HasColumnName("user_agent");

        builder.Property(e => e.RequestId)
            .HasColumnName("request_id");

        builder.Property(e => e.OccurredAt)
            .HasColumnName("occurred_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Company>().WithMany()
            .HasForeignKey(d => d.CompanyId)
            .HasConstraintName("instance_audit_event_company_id_fkey");
    }
}
