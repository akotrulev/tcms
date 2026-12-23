using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Assist.Persistence;

internal sealed class ServerAgentConfiguration : IEntityTypeConfiguration<ServerAgent>
{
    public void Configure(EntityTypeBuilder<ServerAgent> builder)
    {
        builder.ToTable("server_agent");

        builder.HasKey(e => e.Id).HasName("server_agent_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "uq_server_agent_project").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.Model)
            .HasColumnName("model");

        builder.Property(e => e.KeyCiphertext)
            .HasColumnName("key_ciphertext");

        builder.Property(e => e.KeyHint)
            .HasColumnName("key_hint");

        builder.Property(e => e.Enabled)
            .HasColumnName("enabled")
            .HasDefaultValue(true);

        builder.Property(e => e.MonthlyTokenBudget)
            .HasColumnName("monthly_token_budget")
            .HasDefaultValue(2000000L);

        builder.Property(e => e.KeyRefusedAt)
            .HasColumnName("key_refused_at");

        builder.Property(e => e.KeyRefusedCode)
            .HasColumnName("key_refused_code");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();

        builder.Property(e => e.DailyDigest)
            .HasColumnName("daily_digest")
            .HasDefaultValue(true);
    }
}
