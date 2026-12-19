using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;

namespace Tcms.Tracker.Boards;

/// <summary>Everything a card face reads, for one project.</summary>
/// <param name="Issues">The project's live issues, unordered.</param>
/// <param name="Labels">Each label an issue carries, one row per assignment, in label name order.</param>
internal sealed record ProjectRows(
    IReadOnlyList<IssueRow> Issues,
    IssueCatalogue Catalogue,
    IReadOnlyList<IssueTransitionRow> Transitions,
    IReadOnlyList<(Guid IssueId, Label Label)> Labels,
    IReadOnlyDictionary<Guid, UserRef> People,
    IReadOnlyDictionary<Guid, ReleaseRef> Releases,
    LinkedCases Linked,
    ReviewSettings Policy);
