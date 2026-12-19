using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class BoardColumnStatusConfiguration : IEntityTypeConfiguration<BoardColumnStatus>
{
    public void Configure(EntityTypeBuilder<BoardColumnStatus> builder)
    {
        builder.ToTable("board_column_status");

        builder.HasKey(e => new { e.CompanyId, e.ColumnId, e.StatusId }).HasName("board_column_status_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ColumnId }, "ix_board_column_status_column");

        builder.HasIndex(e => new { e.CompanyId, e.BoardId, e.StatusId }, "uq_board_column_status").IsUnique();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.BoardId)
            .HasColumnName("board_id");

        builder.Property(e => e.ColumnId)
            .HasColumnName("column_id");

        builder.Property(e => e.StatusId)
            .HasColumnName("status_id");

        builder.HasOne<Board>().WithMany()
            .HasForeignKey(d => d.BoardId)
            .HasConstraintName("board_column_status_board_id_fkey");

        builder.HasOne<BoardColumn>().WithMany()
            .HasForeignKey(d => d.ColumnId)
            .HasConstraintName("board_column_status_column_id_fkey");

        builder.HasOne<IssueStatus>().WithMany()
            .HasForeignKey(d => d.StatusId)
            .HasConstraintName("board_column_status_status_id_fkey");
    }
}
