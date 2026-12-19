using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Billing.Persistence;

/// <summary>
/// Beside the scaffolded <see cref="InvoiceConfiguration"/>, which a re-scaffold overwrites: a column with a constant default is
/// otherwise left out of the insert when the value is the CLR default, so terms of 0 days (due on receipt) were stored as 30.
/// </summary>
internal sealed class InvoiceValuesConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder) => builder.Property(e => e.TermsDays).ValueGeneratedNever();
}
