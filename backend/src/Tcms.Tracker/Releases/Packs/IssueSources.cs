using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using CommentRow = Tcms.Tracker.Persistence.IssueComment;
using DocLinkRow = Tcms.Tracker.Persistence.IssueDocLink;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>The rows one issue's material is read from and versioned by.</summary>
/// <param name="Comments">Every comment, oldest first.</param>
/// <param name="Tasks">The live issues under it, by number.</param>
/// <param name="Links">Its linked pages and addresses, in the issue page's order.</param>
/// <param name="Verdicts">Every verdict on it, in every release, newest first.</param>
internal sealed record IssueSources(
    IssueRow Issue,
    IReadOnlyList<CommentRow> Comments,
    IReadOnlyList<IssueRow> Tasks,
    IReadOnlyList<DocLinkRow> Links,
    IReadOnlyList<ReleaseCheckRow> Verdicts)
{
    public string Version() => MaterialVersion.Of(new MaterialSource(
        Issue.Title,
        Issue.Description,
        CriteriaColumn.Parse(Issue.AcceptanceCriteria).Select(criterion => criterion.Text).ToList(),
        Comments.Select(comment => new MaterialComment(comment.Id, comment.EditedAt)).ToList(),
        Tasks.Select(task => new MaterialTask(task.Title, task.Description)).ToList(),
        Links.Select(link => link.BlockExcerpt).ToList(),
        Verdicts.FirstOrDefault(check => check.Outcome == Http.Contract.TestVerdictResult.FAIL)?.Id));
}
