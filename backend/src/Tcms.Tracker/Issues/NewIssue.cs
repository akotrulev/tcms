using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>A new issue whose fields, parent and start status are already validated.</summary>
/// <param name="Body">What was asked: the stack, release, flags and sorting values are read from it.</param>
/// <param name="Edit">The validated fields of <paramref name="Body"/>.</param>
/// <param name="Intent">The idempotency key to store, or null.</param>
internal sealed record NewIssue(
    IssueBody Body, IssueEdit Edit, IssueTypeRow Type, Guid StatusId, Guid? ParentId, string? Intent);

/// <summary>What <see cref="IssueWriteService.InsertAsync"/> came to: the row it saved, or why it wrote nothing.</summary>
internal sealed record IssueInsert(IssueWrite? Refusal, IssueRow? Row, bool SortRequested);
