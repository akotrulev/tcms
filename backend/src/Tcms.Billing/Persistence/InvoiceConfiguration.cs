using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Billing.Persistence;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoice");

        builder.HasKey(e => e.Id).HasName("invoice_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ClientId, e.PeriodStart }, "ix_invoice_client").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.Status, e.PeriodStart }, "ix_invoice_status").IsDescending(false, false, true);

        builder.HasIndex(e => new { e.CompanyId, e.Number }, "uq_invoice_number").IsUnique();

        builder.HasIndex(e => new { e.CompanyId, e.Seq }, "uq_invoice_seq").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ClientId)
            .HasColumnName("client_id");

        builder.Property(e => e.Seq)
            .HasColumnName("seq");

        builder.Property(e => e.Number)
            .HasColumnName("number");

        builder.Property(e => e.PeriodStart)
            .HasColumnName("period_start");

        builder.Property(e => e.PeriodEnd)
            .HasColumnName("period_end");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'DRAFT'::text");

        builder.Property(e => e.Currency)
            .HasColumnName("currency");

        builder.Property(e => e.TermsDays)
            .HasColumnName("terms_days")
            .HasDefaultValue(30);

        builder.Property(e => e.TotalAmount)
            .HasColumnName("total_amount")
            .HasPrecision(14, 2);

        builder.Property(e => e.BillToId)
            .HasColumnName("bill_to_id");

        builder.Property(e => e.IssuedAt)
            .HasColumnName("issued_at");

        builder.Property(e => e.IssuedBy)
            .HasColumnName("issued_by");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.LockVersion)
            .HasColumnName("lock_version")
            .IsConcurrencyToken();
    }
}
