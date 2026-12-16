using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class ApiTokenLookupConfiguration : IEntityTypeConfiguration<ApiTokenLookup>
{
    public void Configure(EntityTypeBuilder<ApiTokenLookup> builder)
    {
        builder.ToTable("api_token_lookup");

        builder.HasKey(e => e.TokenHash).HasName("api_token_lookup_pkey");

        builder.HasIndex(e => e.TokenId, "api_token_lookup_token_idx").IsUnique();

        builder.Property(e => e.TokenHash)
            .HasColumnName("token_hash");

        builder.Property(e => e.TokenId)
            .HasColumnName("token_id");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.HasOne<ApiToken>().WithOne()
            .HasForeignKey<ApiTokenLookup>(d => d.TokenId)
            .HasConstraintName("api_token_lookup_token_id_fkey");
    }
}
