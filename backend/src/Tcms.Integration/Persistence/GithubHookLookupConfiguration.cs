using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Integration.Persistence;

internal sealed class GithubHookLookupConfiguration : IEntityTypeConfiguration<GithubHookLookup>
{
    public void Configure(EntityTypeBuilder<GithubHookLookup> builder)
    {
        builder.ToTable("github_hook_lookup");

        builder.HasKey(e => e.HookId).HasName("github_hook_lookup_pkey");

        builder.Property(e => e.HookId)
            .HasColumnName("hook_id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.HasOne<GithubConnection>().WithOne()
            .HasForeignKey<GithubHookLookup>(d => d.HookId)
            .HasConstraintName("github_hook_lookup_hook_id_fkey");
    }
}
