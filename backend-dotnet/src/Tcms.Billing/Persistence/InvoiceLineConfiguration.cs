using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Billing.Persistence;

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("invoice_line");

        builder.HasKey(e => e.Id).HasName("invoice_line_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.InvoiceId, e.ProjectId }, "ix_invoice_line_invoice");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.InvoiceId)
            .HasColumnName("invoice_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.Scope)
            .HasColumnName("scope");

        builder.Property(e => e.PersonId)
            .HasColumnName("person_id");

        builder.Property(e => e.RoleId)
            .HasColumnName("role_id");

        builder.Property(e => e.AppliesTo)
            .HasColumnName("applies_to");

        builder.Property(e => e.Hours)
            .HasColumnName("hours")
            .HasPrecision(10, 2);

        builder.Property(e => e.RateApplied)
            .HasColumnName("rate_applied")
            .HasPrecision(12, 2);

        builder.Property(e => e.Amount)
            .HasColumnName("amount")
            .HasPrecision(14, 2);

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Invoice>().WithMany()
            .HasForeignKey(d => d.InvoiceId)
            .HasConstraintName("invoice_line_invoice_id_fkey");
    }
}
