using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run.
namespace Tcms.Tracker.Persistence;

internal sealed class IssuePullRequestConfiguration : IEntityTypeConfiguration<IssuePullRequest>
{
    public void Configure(EntityTypeBuilder<IssuePullRequest> builder)
    {
        builder.ToTable("issue_pull_request");

        builder.HasKey(e => e.Id).HasName("issue_pull_request_pkey");

        builder.HasIndex(e => new { e.CompanyId, e.ProjectId, e.Url }, "idx_issue_pull_request_url");

        builder.HasIndex(e => new { e.CompanyId, e.IssueId, e.Url }, "uq_issue_pull_request_url").IsUnique();

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(e => e.CompanyId)
            .HasColumnName("company_id");

        builder.Property(e => e.ProjectId)
            .HasColumnName("project_id");

        builder.Property(e => e.IssueId)
            .HasColumnName("issue_id");

        builder.Property(e => e.Url)
            .HasColumnName("url");

        builder.Property(e => e.RepositoryName)
            .HasColumnName("repository_name");

        builder.Property(e => e.Number)
            .HasColumnName("number");

        builder.Property(e => e.Title)
            .HasColumnName("title");

        builder.Property(e => e.BaseBranch)
            .HasColumnName("base_branch");

        builder.Property(e => e.AuthorLogin)
            .HasColumnName("author_login");

        builder.Property(e => e.State)
            .HasColumnName("state");

        builder.Property(e => e.Delivers)
            .HasColumnName("delivers");

        builder.Property(e => e.IntoDefault)
            .HasColumnName("into_default");

        builder.Property(e => e.FromFork)
            .HasColumnName("from_fork");

        builder.Property(e => e.MergeHeld)
            .HasColumnName("merge_held");

        builder.Property(e => e.GithubUpdatedAt)
            .HasColumnName("github_updated_at");

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasDefaultValueSql("now()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasDefaultValueSql("now()");

        builder.HasOne<Issue>().WithMany()
            .HasForeignKey(d => d.IssueId)
            .HasConstraintName("issue_pull_request_issue_id_fkey");
    }
}
