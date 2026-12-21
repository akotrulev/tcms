using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Assist.Persistence;

internal sealed class AiJobLeaseConfiguration : IEntityTypeConfiguration<AiJobLease>
{
    public void Configure(EntityTypeBuilder<AiJobLease> builder)
    {
        builder.ToTable("ai_job_lease");

        builder.HasKey(e => e.LeaseId).HasName("ai_job_lease_pkey");

        builder.HasIndex(e => e.JobId, "uq_ai_job_lease_job").IsUnique();

        builder.Property(e => e.LeaseId)
            .HasColumnName("lease_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.JobId)
            .HasColumnName("job_id");

        builder.HasOne<AiJob>().WithOne()
            .HasForeignKey<AiJobLease>(d => d.JobId)
            .HasConstraintName("ai_job_lease_job_id_fkey");
    }
}
