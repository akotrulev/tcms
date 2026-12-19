using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Crm.Persistence;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("client");

        builder.HasKey(e => e.Id).HasName("client_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.AccountManagerId }, "ix_client_manager");

        builder.HasIndex(e => new { e.CompanyId, e.Status, e.Name }, "ix_client_status");

        builder.HasIndex(e => new { e.CompanyId, e.Name }, "uq_client_name").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Location)
            .HasColumnName("location");

        builder.Property(e => e.Industry)
            .HasColumnName("industry");

        builder.Property(e => e.Notes)
            .HasColumnName("notes");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'ACTIVE'::text");

        builder.Property(e => e.AccountManagerId)
            .HasColumnName("account_manager_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedBy)
            .HasColumnName("updated_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
