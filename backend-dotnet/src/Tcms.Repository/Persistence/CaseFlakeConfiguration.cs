using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Repository.Persistence;

internal sealed class CaseFlakeConfiguration : IEntityTypeConfiguration<CaseFlake>
{
    public void Configure(EntityTypeBuilder<CaseFlake> builder)
    {
        builder.ToTable("case_flake");

        builder.HasKey(e => e.CaseId).HasName("case_flake_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "case_flake_quarantined_idx").HasFilter("quarantined");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.FlakeScore }, "case_flake_score_idx")
            .IsDescending(false, false, true)
            .HasFilter("(flake_score IS NOT NULL)");

        builder.Property(e => e.CaseId)
            .HasColumnName("case_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Executions)
            .HasColumnName("executions");

        builder.Property(e => e.Transitions)
            .HasColumnName("transitions");

        builder.Property(e => e.Alternations)
            .HasColumnName("alternations");

        builder.Property(e => e.Cells)
            .HasColumnName("cells");

        builder.Property(e => e.FlakeScore)
            .HasColumnName("flake_score")
            .HasPrecision(5, 4);

        builder.Property(e => e.LastAlternationAt)
            .HasColumnName("last_alternation_at");

        builder.Property(e => e.ComputedAt)
            .HasColumnName("computed_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.Quarantined)
            .HasColumnName("quarantined");

        builder.Property(e => e.QuarantinedAt)
            .HasColumnName("quarantined_at");

        builder.Property(e => e.QuarantinedBy)
            .HasColumnName("quarantined_by");

        builder.Property(e => e.QuarantineReason)
            .HasColumnName("quarantine_reason");

        builder.HasOne<TestCase>().WithOne()
            .HasForeignKey<CaseFlake>(d => d.CaseId)
            .HasConstraintName("case_flake_case_id_fkey");
    }
}
