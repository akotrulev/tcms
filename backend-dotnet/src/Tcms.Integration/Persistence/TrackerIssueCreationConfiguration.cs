using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class TrackerIssueCreationConfiguration : IEntityTypeConfiguration<TrackerIssueCreation>
{
    public void Configure(EntityTypeBuilder<TrackerIssueCreation> builder)
    {
        builder.ToTable("tracker_issue_creation");

        builder.HasKey(e => e.Id).HasName("tracker_issue_creation_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.UserId, e.IdempotencyKey }, "tracker_issue_creation_idempotency_idx")
            .IsUnique()
            .HasFilter("(idempotency_key IS NOT NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.CreatedAt }, "tracker_issue_creation_project_idx").IsDescending(false, false, true);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.BindingId)
            .HasColumnName("binding_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.ExecutionId)
            .HasColumnName("execution_id");

        builder.Property(e => e.Status)
            .HasColumnName("status");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.ExternalId)
            .HasColumnName("external_id");

        builder.Property(e => e.ExternalKey)
            .HasColumnName("external_key");

        builder.Property(e => e.Url)
            .HasColumnName("url");

        builder.Property(e => e.Error)
            .HasColumnName("error");

        builder.Property(e => e.IdempotencyKey)
            .HasColumnName("idempotency_key");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CompletedAt)
            .HasColumnName("completed_at");

        builder.HasOne<TrackerBinding>().WithMany()
            .HasForeignKey(d => d.BindingId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("tracker_issue_creation_binding_id_fkey");
    }
}
