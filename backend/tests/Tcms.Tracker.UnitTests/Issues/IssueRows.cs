using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Issue rows built by the entity's own factory, with everything a test does not care about held still.</summary>
internal static class IssueRows
{
    public static readonly DateTimeOffset Filed = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    public static IssueRow Of(IssueEdit edit, long seq = 1, Guid statusId = default, IssuePlacement? placement = null) => IssueRow.Create(
        default, default, default, $"ACME-{seq}", seq, default, statusId, null, edit, placement ?? IssuePlacement.None, false, default, null,
        Filed);
}
