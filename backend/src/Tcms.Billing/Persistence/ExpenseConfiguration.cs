using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Billing.Persistence;

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expense");

        builder.HasKey(e => e.Id).HasName("expense_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.IncurredOn }, "ix_expense_project");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.IncurredOn)
            .HasColumnName("incurred_on");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.Amount)
            .HasColumnName("amount")
            .HasPrecision(14, 2);

        builder.Property(e => e.Currency)
            .HasColumnName("currency");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");
    }
}
