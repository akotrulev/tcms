using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Work;

/// <summary>
/// The cards of one board, from rows already read (the Java <c>BoardService</c>'s assembly). An issue is the one card that
/// is a row; every other card's status is computed here on each read and stored nowhere, its id is synthetic, and it
/// offers no move. The filter and the order are applied to the assembled cards, so all three boards share one assembly.
/// </summary>
internal static class BoardCards
{
    /// <summary>A derived card has no priority of its own: it sits in the middle of the sort.</summary>
    private const Priority DerivedPriority = Priority.MEDIUM;

    private const string EpicLevel = "EPIC";

    public static IReadOnlyList<BoardCard> Assemble(BoardRows rows, Guid viewerId, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var moves = rows.Moves.ToLookup(move => move.FromStatusId, RefOf);
        return
        [
            .. rows.Issues.Select(issue => IssueCard(rows, issue, moves, viewerId, today)),
            .. rows.Executions.Select(execution => ExecutionCard(rows, execution)),
            .. rows.Flagged.Select(flagged => MaintenanceCard(rows, flagged)),
            .. rows.Reviews.Select(review => ReviewCard(rows, review)),
            .. rows.Quarantined.Select(quarantined => QuarantineCard(rows, quarantined)),
        ];
    }

    /// <summary>The cards assigned to one of <paramref name="assignees"/>; an unassigned card is nobody's.</summary>
    public static IReadOnlyList<BoardCard> AssignedTo(IReadOnlyList<BoardCard> cards, IReadOnlySet<Guid> assignees) =>
        [.. cards.Where(card => card.Assignee is { } person && assignees.Contains(person.Id))];

    /// <summary>Overdue first, then by priority, then by id, so cards keep their places from one read to the next.</summary>
    public static IReadOnlyList<BoardCard> Sorted(IReadOnlyList<BoardCard> cards) =>
        [.. cards
            .OrderByDescending(card => card.Overdue)
            .ThenBy(card => Rank(card.Priority))
            .ThenBy(card => card.Id, StringComparer.Ordinal)];

    private static int Rank(Priority? priority) => priority switch
    {
        Priority.CRITICAL => 0,
        Priority.HIGH => 1,
        Priority.MEDIUM => 2,
        Priority.LOW => 3,
        _ => 4,
    };

    private static BoardCard IssueCard(
        BoardRows rows, AssignedIssue issue, ILookup<Guid, IssueStatusRef> moves, Guid viewerId, DateOnly today)
    {
        var withholdDone = issue.AssigneeId == viewerId && rows.CloseGuarded.Contains(issue.ProjectId);
        IReadOnlyList<IssueStatusRef> legal = issue.TypeLevel == EpicLevel
            ? []
            : [.. moves[issue.StatusId].Where(move => !withholdDone || move.Kind != IssueStatusKind.DONE)];

        return new BoardCard(
            legal,
            AnnotationOf(rows, BoardCardKind.ISSUE, issue.IssueId),
            PersonOf(rows, issue.AssigneeId),
            derived: false,
            issue.Description,
            Instant.Day(issue.DueDate),
            issue.IssueKey,
            BoardCardKind.ISSUE,
            linkedKey: null,
            overdue: issue.DueDate < today,
            issue.Priority is { } priority ? ContractEnum.Parse<Priority>(priority) : null,
            issue.ProjectId,
            rows.ProjectKeys[issue.ProjectId],
            issue.IssueId,
            nameof(BoardCardKind.ISSUE),
            new Status(ContractEnum.Parse<IssueStatusKind>(issue.StatusKind), issue.StatusName),
            issue.Title);
    }

    private static BoardCard ExecutionCard(BoardRows rows, AssignedExecution execution) =>
        DerivedCard(
            rows,
            BoardCardKind.EXECUTION,
            $"execution:{execution.ExecutionId:D}",
            ("EXECUTION", execution.ExecutionId),
            new Status(IssueStatusKind.IN_PROGRESS, "In Progress"),
            execution.ProjectId,
            execution.CaseKey,
            execution.CaseTitle,
            $"Execute in {execution.RunName}",
            execution.AssigneeId);

    private static BoardCard MaintenanceCard(BoardRows rows, FlaggedCase flagged) =>
        DerivedCard(
            rows,
            BoardCardKind.CASE_MAINTENANCE,
            $"case:{flagged.CaseId:D}",
            ("CASE", flagged.CaseId),
            ToDo(),
            flagged.ProjectId,
            flagged.CaseKey,
            flagged.CaseTitle,
            string.Join(", ", flagged.Signals),
            flagged.OwnerId);

    /// <summary>The source is the artifact under review, not the review: it is what the card opens.</summary>
    private static BoardCard ReviewCard(BoardRows rows, PendingReview review) =>
        DerivedCard(
            rows,
            BoardCardKind.REVIEW,
            $"review:{review.ReviewId:D}:{review.ReviewerId:D}",
            (review.SubjectType, review.SubjectId),
            ToDo(),
            review.ProjectId,
            review.SubjectKey,
            review.SubjectTitle,
            PersonOf(rows, review.RequestedBy) is { } asker ? $"Review requested by {asker.DisplayName}" : "Review requested",
            review.ReviewerId);

    /// <summary>Assigned to the case's owner, who owes the fix; the description names who decided.</summary>
    private static BoardCard QuarantineCard(BoardRows rows, QuarantinedCase quarantined) =>
        DerivedCard(
            rows,
            BoardCardKind.QUARANTINE,
            $"quarantine:{quarantined.CaseId:D}",
            ("CASE", quarantined.CaseId),
            ToDo(),
            quarantined.ProjectId,
            quarantined.CaseKey,
            quarantined.CaseTitle,
            PersonOf(rows, quarantined.QuarantinedBy) is { } decider
                ? $"Quarantined by {decider.DisplayName} — {quarantined.Reason}"
                : $"Quarantined — {quarantined.Reason}",
            quarantined.OwnerId);

    /// <summary>
    /// The annotation is looked up by the card's <paramref name="kind"/> and source id, not by its source type: a flagged
    /// and quarantined case makes two cards that open the same case.
    /// </summary>
    private static BoardCard DerivedCard(
        BoardRows rows,
        BoardCardKind kind,
        string id,
        (string Type, Guid Id) source,
        Status status,
        Guid projectId,
        string linkedKey,
        string title,
        string description,
        Guid? assigneeId) =>
        new(
            [],
            AnnotationOf(rows, kind, source.Id),
            PersonOf(rows, assigneeId),
            derived: true,
            description,
            dueDate: null,
            id,
            kind,
            linkedKey,
            overdue: false,
            DerivedPriority,
            projectId,
            rows.ProjectKeys[projectId],
            source.Id,
            source.Type,
            status,
            title);

    private static Status ToDo() => new(IssueStatusKind.NOT_STARTED, "To do");

    private static IssueStatusRef RefOf(LegalMove move) =>
        new(move.ToStatusId, ContractEnum.Parse<IssueStatusKind>(move.ToKind), move.ToName, move.ToPosition, ContractEnum.ParseOrNull<IssueStatusRole>(move.ToRole));

    private static UserRef? PersonOf(BoardRows rows, Guid? userId) =>
        userId is { } id ? rows.People.GetValueOrDefault(id) : null;

    private static CardAnnotation? AnnotationOf(BoardRows rows, BoardCardKind kind, Guid sourceId) =>
        rows.Annotations.GetValueOrDefault((kind.ToString(), sourceId));
}
