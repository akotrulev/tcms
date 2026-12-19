using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Work.Persistence;

internal sealed class CardAnnotationConfiguration : IEntityTypeConfiguration<CardAnnotation>
{
    public void Configure(EntityTypeBuilder<CardAnnotation> builder)
    {
        builder.ToTable("derived_item_annotation");

        builder.HasKey(e => new { e.UserId, e.SourceType, e.SourceId }).HasName("derived_item_annotation_pkey");

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id");

        builder.Property(e => e.SourceType)
            .HasColumnName("source_type");

        builder.Property(e => e.SourceId)
            .HasColumnName("source_id");

        builder.Property(e => e.Note)
            .HasColumnName("note");

        builder.Property(e => e.PersonalDueDate)
            .HasColumnName("personal_due_date");

        builder.Property(e => e.Flagged)
            .HasColumnName("flagged");
    }
}
