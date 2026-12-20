using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Auth.Persistence;

internal sealed class SocialLoginAttemptConfiguration : IEntityTypeConfiguration<SocialLoginAttempt>
{
    public void Configure(EntityTypeBuilder<SocialLoginAttempt> builder)
    {
        builder.ToTable("social_login_attempt");

        builder.HasKey(e => e.Id).HasName("social_login_attempt_pkey");

        builder.HasIndex(e => e.StateHash, "uq_social_login_attempt_state").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.Provider)
            .HasColumnName("provider");

        builder.Property(e => e.Intent)
            .HasColumnName("intent");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.StateHash)
            .HasColumnName("state_hash");

        builder.Property(e => e.CodeVerifier)
            .HasColumnName("code_verifier");

        builder.Property(e => e.Nonce)
            .HasColumnName("nonce");

        builder.Property(e => e.RedirectUri)
            .HasColumnName("redirect_uri");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(e => e.ExpiresAt)
            .HasColumnName("expires_at");

        builder.Property(e => e.ConsumedAt)
            .HasColumnName("consumed_at");
    }
}
