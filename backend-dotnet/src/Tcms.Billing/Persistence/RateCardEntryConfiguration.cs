using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Billing.Persistence;

internal sealed class RateCardEntryConfiguration : IEntityTypeConfiguration<RateCardEntry>
{
    public void Configure(EntityTypeBuilder<RateCardEntry> builder)
    {
        builder.ToTable("rate_card_entry");

        builder.HasKey(e => e.Id).HasName("rate_card_entry_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.RateCardId, e.EffectiveFrom }, "ix_rate_card_entry_card").IsDescending(false, false, true);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.RateCardId)
            .HasColumnName("rate_card_id");

        builder.Property(e => e.Scope)
            .HasColumnName("scope");

        builder.Property(e => e.PersonId)
            .HasColumnName("person_id");

        builder.Property(e => e.RoleId)
            .HasColumnName("role_id");

        builder.Property(e => e.HourlyRate)
            .HasColumnName("hourly_rate")
            .HasPrecision(12, 2);

        builder.Property(e => e.EffectiveFrom)
            .HasColumnName("effective_from");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.HasOne<RateCard>().WithMany()
            .HasForeignKey(d => d.RateCardId)
            .HasConstraintName("rate_card_entry_rate_card_id_fkey");
    }
}
