using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Billing.Persistence;

internal sealed class InvoiceLineEntryConfiguration : IEntityTypeConfiguration<InvoiceLineEntry>
{
    public void Configure(EntityTypeBuilder<InvoiceLineEntry> builder)
    {
        builder.ToTable("invoice_line_entry");

        builder.HasKey(e => e.Id).HasName("invoice_line_entry_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.InvoiceLineId }, "ix_invoice_line_entry_line");

        builder.HasIndex(e => new { e.CompanyId, e.TimeEntryId }, "uq_invoice_line_entry_time").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.InvoiceLineId)
            .HasColumnName("invoice_line_id");

        builder.Property(e => e.TimeEntryId)
            .HasColumnName("time_entry_id");

        builder.Property(e => e.SpentOn)
            .HasColumnName("spent_on");

        builder.Property(e => e.Hours)
            .HasColumnName("hours")
            .HasPrecision(5, 2);

        builder.Property(e => e.PersonName)
            .HasColumnName("person_name");

        builder.Property(e => e.SubjectKey)
            .HasColumnName("subject_key");

        builder.Property(e => e.SubjectTitle)
            .HasColumnName("subject_title");

        builder.Property(e => e.ApprovedAt)
            .HasColumnName("approved_at");

        builder.Property(e => e.ApprovedBy)
            .HasColumnName("approved_by");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<InvoiceLine>().WithMany()
            .HasForeignKey(d => d.InvoiceLineId)
            .HasConstraintName("invoice_line_entry_invoice_line_id_fkey");
    }
}
