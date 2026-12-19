using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ImportRunConfiguration : IEntityTypeConfiguration<ImportRun>
{
    public void Configure(EntityTypeBuilder<ImportRun> builder)
    {
        builder.ToTable("import_run");

        builder.HasKey(e => e.Id).HasName("import_run_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.StartedAt }, "ix_import_run_project").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Provider, e.SiteUrl, e.SourceProjectKey }, "uq_import_run_completed_source")
            .IsUnique()
            .HasFilter("(status = 'COMPLETED'::text)");

        builder.HasIndex(e => new { e.CompanyId, e.CreatedIdempotencyKey }, "uq_import_run_idempotency")
            .IsUnique()
            .HasFilter("(created_idempotency_key IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.SiteUrl)
            .HasColumnName("site_url");

        builder.Property(e => e.AccountEmail)
            .HasColumnName("account_email");

        builder.Property(e => e.SourceProjectKey)
            .HasColumnName("source_project_key");

        builder.Property(e => e.Status)
            .HasColumnName("status");

        builder.Property(e => e.IssuesImported)
            .HasColumnName("issues_imported");

        builder.Property(e => e.ReleasesCreated)
            .HasColumnName("releases_created");

        builder.Property(e => e.CommentsImported)
            .HasColumnName("comments_imported");

        builder.Property(e => e.LabelsCreated)
            .HasColumnName("labels_created");

        builder.Property(e => e.DroppedValueCount)
            .HasColumnName("dropped_value_count");

        builder.Property(e => e.LabelPerSprint)
            .HasColumnName("label_per_sprint");

        builder.Property(e => e.BacklogOrderPreserved)
            .HasColumnName("backlog_order_preserved");

        builder.Property(e => e.StatusMapping)
            .HasColumnName("status_mapping")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.People)
            .HasColumnName("people")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.FailureReason)
            .HasColumnName("failure_reason");

        builder.Property(e => e.StartedAt)
            .HasColumnName("started_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.StartedBy)
            .HasColumnName("started_by");

        builder.Property(e => e.FinishedAt)
            .HasColumnName("finished_at");

        builder.Property(e => e.CreatedIdempotencyKey)
            .HasColumnName("created_idempotency_key");
    }
}
