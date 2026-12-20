using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Tcms.Tracker.Persistence;

/// <summary>
/// <c>issue.rank</c> is filled on insert by V5's <c>issue_rank_default</c> trigger when the insert names none (the next place in
/// its project). Without this an insert would send the CLR default <c>0</c>, which the trigger reads as a rank somebody chose.
/// Beside the scaffolded configuration because no column default says so to the scaffold.
/// </summary>
internal sealed class IssueRankConfiguration : IEntityTypeConfiguration<Issue>
{
    public void Configure(EntityTypeBuilder<Issue> builder) => builder.Property(issue => issue.Rank).ValueGeneratedOnAdd();
}
