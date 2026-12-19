using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class BoardColumnConfiguration : IEntityTypeConfiguration<BoardColumn>
{
    public void Configure(EntityTypeBuilder<BoardColumn> builder)
    {
        builder.ToTable("board_column");

        builder.HasKey(e => e.Id).HasName("board_column_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.BoardId }, "ix_board_column_board");

        builder.HasIndex(e => new { e.CompanyId, e.BoardId, e.Position }, "uq_board_column_position").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.BoardId)
            .HasColumnName("board_id");

        builder.Property(e => e.Name)
            .HasColumnName("name");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.WipLimit)
            .HasColumnName("wip_limit");

        builder.Property(e => e.DefaultStatusId)
            .HasColumnName("default_status_id");

        builder.HasOne<Board>().WithMany()
            .HasForeignKey(d => d.BoardId)
            .HasConstraintName("board_column_board_id_fkey");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.DefaultStatusId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("board_column_default_status_id_fkey");
    }
}
