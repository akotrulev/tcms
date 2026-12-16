using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Identity.Persistence;

internal sealed class CompanyEmailDomainConfiguration : IEntityTypeConfiguration<CompanyEmailDomain>
{
    public void Configure(EntityTypeBuilder<CompanyEmailDomain> builder)
    {
        builder.ToTable("company_email_domain");

        builder.HasKey(e => e.Id).HasName("company_email_domain_pkey");

        builder.HasIndex(e => e.Domain, "company_email_domain_domain_idx");

        builder.HasIndex(e => new { e.CompanyId, e.Domain }, "uq_company_email_domain").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Domain)
            .HasColumnName("domain")
            .HasColumnType("citext");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");
    }
}
