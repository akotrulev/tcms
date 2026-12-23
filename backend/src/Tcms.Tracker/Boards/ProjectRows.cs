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
/// <param name="Stacks">Every stack of the project, archived ones too: a card keeps naming the stack it was filed in.</param>
/// <param name="Needs">The needs with an end among the project's live issues.</param>
/// <param name="OpenReleases">Each active stack's open release in stack order, which a board that shows the DONE role offers as groups.</param>
/// <param name="Verdicts">The newest test verdict of each issue that has one, in whichever release, by issue.</param>
/// <param name="RefinementWaiting">How many proposed refinement items wait for review, by issue; an issue with none is absent.</param>
internal sealed record ProjectRows(
    IReadOnlyList<IssueRow> Issues,
    IssueCatalogue Catalogue,
    IReadOnlyList<IssueTransitionRow> Transitions,
    IReadOnlyList<(Guid IssueId, Label Label)> Labels,
    IReadOnlyDictionary<Guid, UserRef> People,
    IReadOnlyDictionary<Guid, ReleaseRef> Releases,
    LinkedCases Linked,
    ReviewSettings Policy,
    IReadOnlyDictionary<Guid, StackRef> Stacks,
    IReadOnlyList<BoardOpenRelease> OpenReleases,
    IssueNeeds Needs,
    IReadOnlyDictionary<Guid, CardVerdict> Verdicts,
    IReadOnlyDictionary<Guid, int> RefinementWaiting);
