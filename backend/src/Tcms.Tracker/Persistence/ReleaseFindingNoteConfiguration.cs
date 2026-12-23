using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class ReleaseFindingNoteConfiguration : IEntityTypeConfiguration<ReleaseFindingNote>
{
    public void Configure(EntityTypeBuilder<ReleaseFindingNote> builder)
    {
        builder.ToTable("release_finding_note");

        builder.HasKey(e => e.Id).HasName("release_finding_note_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.FindingId, e.Id }, "ix_release_finding_note_finding");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.FindingId)
            .HasColumnName("finding_id");

        builder.Property(e => e.Body)
            .HasColumnName("body");

        builder.Property(e => e.RunId)
            .HasColumnName("run_id");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.CreatedBy)
            .HasColumnName("created_by");

        builder.Property(e => e.ByToken)
            .HasColumnName("by_token");

        builder.HasOne<ReleaseFinding>().WithMany()
            .HasForeignKey(d => d.FindingId)
            .HasConstraintName("release_finding_note_finding_id_fkey");

        builder.HasOne<RunbookRun>().WithMany()
            .HasForeignKey(d => d.RunId)
            .HasConstraintName("release_finding_note_run_id_fkey");
    }
}
