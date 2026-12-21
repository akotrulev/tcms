using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class ApiTokenConfiguration : IEntityTypeConfiguration<ApiToken>
{
    public void Configure(EntityTypeBuilder<ApiToken> builder)
    {
        builder.ToTable("api_token");

        builder.HasKey(e => e.Id).HasName("api_token_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.CreatedAt }, "api_token_company_idx").IsDescending(false, true);

        builder.HasIndex(e => new { e.CompanyId, e.OwnerId, e.ProjectId }, "api_token_in_app_assistant_idx")
            .IsUnique()
            .HasFilter("((purpose = 'IN_APP_ASSISTANT'::text) AND (revoked_at IS NULL))")
            .AreNullsDistinct(false);

        builder.HasIndex(e => new { e.CompanyId, e.Name }, "api_token_name_idx")
            .IsUnique()
            .HasFilter("(revoked_at IS NULL)");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId }, "api_token_server_agent_idx")
            .IsUnique()
            .HasFilter("((purpose = 'SERVER_AGENT'::text) AND (revoked_at IS NULL))");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.OwnerId)
            .HasColumnName("owner_id");

        builder.Property(e => e.RoleId)
            .HasColumnName("role_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(e => e.LastUsedAt)
            .HasColumnName("last_used_at");

        builder.Property(e => e.RevokedAt)
            .HasColumnName("revoked_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.TokenPrefix)
            .HasColumnName("token_prefix");

        builder.Property(e => e.Purpose)
            .HasColumnName("purpose")
            .HasDefaultValueSql("'API'::text");

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => d.OwnerId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("api_token_owner_id_fkey");

        builder.HasOne<Role>().WithMany()
            .HasForeignKey(d => d.RoleId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("api_token_role_id_fkey");
    }
}
