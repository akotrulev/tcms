using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class UploadLinkLookupConfiguration : IEntityTypeConfiguration<UploadLinkLookup>
{
    public void Configure(EntityTypeBuilder<UploadLinkLookup> builder)
    {
        builder.ToTable("upload_link_lookup");

        builder.HasKey(e => e.TokenHash).HasName("upload_link_lookup_pkey");

        builder.HasIndex(e => e.LinkId, "upload_link_lookup_link_idx").IsUnique();

        builder.Property(e => e.TokenHash)
            .HasColumnName("token_hash");

        builder.Property(e => e.LinkId)
            .HasColumnName("link_id");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.HasOne<UploadLink>().WithOne()
            .HasForeignKey<UploadLinkLookup>(d => d.LinkId)
            .HasConstraintName("upload_link_lookup_link_id_fkey");
    }
}
