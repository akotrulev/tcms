using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class RefinementItemConfiguration : IEntityTypeConfiguration<RefinementItem>
{
    public void Configure(EntityTypeBuilder<RefinementItem> builder)
    {
        builder.ToTable("refinement_item");

        builder.HasKey(e => e.Id).HasName("refinement_item_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.Status }, "ix_refinement_item_issue");

        builder.HasIndex(e => new { e.CompanyId, e.ProposalId, e.Position }, "ix_refinement_item_proposal");

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProposalId)
            .HasColumnName("proposal_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Kind)
            .HasColumnName("kind");

        builder.Property(e => e.Position)
            .HasColumnName("position");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.Description)
            .HasColumnName("description");

        builder.Property(e => e.TypeId)
            .HasColumnName("type_id");

        builder.Property(e => e.StackId)
            .HasColumnName("stack_id");

        builder.Property(e => e.Criteria)
            .HasColumnName("criteria")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.Needs)
            .HasColumnName("needs")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasColumnType("jsonb");

        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasDefaultValueSql("'PENDING'::text");

        builder.Property(e => e.Edited)
            .HasColumnName("edited");

        builder.Property(e => e.CreatedIssueId)
            .HasColumnName("created_issue_id");

        builder.Property(e => e.DecidedAt)
            .HasColumnName("decided_at");

        builder.Property(e => e.DecidedBy)
            .HasColumnName("decided_by");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.CreatedIssueId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("refinement_item_created_issue_id_fkey");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("refinement_item_issue_id_fkey");

        builder.HasOne<RefinementProposal>().WithMany()
            .HasForeignKey(d => d.ProposalId)
            .HasConstraintName("refinement_item_proposal_id_fkey");

        builder.HasOne<Stack>().WithMany()
            .HasForeignKey(d => d.StackId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("refinement_item_stack_id_fkey");

        builder.HasOne<IssueType>().WithMany()
            .HasForeignKey(d => d.TypeId)
            .HasConstraintName("refinement_item_type_id_fkey");
    }
}
