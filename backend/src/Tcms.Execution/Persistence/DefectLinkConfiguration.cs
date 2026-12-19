using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Execution.Persistence;

internal sealed class DefectLinkConfiguration : IEntityTypeConfiguration<DefectLink>
{
    public void Configure(EntityTypeBuilder<DefectLink> builder)
    {
        builder.ToTable("defect_link");

        builder.HasKey(e => e.Id).HasName("defect_link_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ExecutionId, e.Provider, e.ExternalKey }, "defect_link_execution_key_idx")
            .IsUnique()
            .HasFilter("(execution_id IS NOT NULL)");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ExecutionId)
            .HasColumnName("execution_id");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.ExternalKey)
            .HasColumnName("external_key");

        builder.Property(e => e.Url)
            .HasColumnName("url");

        builder.Property(e => e.StatusCache)
            .HasColumnName("status_cache");

        builder.Property(e => e.SyncedAt)
            .HasColumnName("synced_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<TestExecution>().WithMany()
            .HasForeignKey(d => d.ExecutionId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("defect_link_execution_id_fkey");
    }
}
