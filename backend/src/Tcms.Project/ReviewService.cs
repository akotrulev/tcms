using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AssignmentEntity = Tcms.Project.Persistence.ReviewAssignment;
using CommentEntity = Tcms.Project.Persistence.ReviewComment;
using ParticipationEntity = Tcms.Project.Persistence.ReviewParticipation;
using ReviewEntity = Tcms.Project.Persistence.Review;
using ReviewView = Tcms.Http.Contract.Review;

namespace Tcms.Project;

/// <summary>
/// The review record — the Java <c>ReviewService</c>: what the status ladders tell it (<see cref="IReviewLadder"/>), and the
/// reads and five writes behind <c>/projects/{projectId}/reviews</c>. It records <c>review.requested</c>,
/// <c>review.endorsed</c>, <c>review.changes_requested</c> and <c>review.approved</c> on the outbox in the same save as the row
/// each is about, and nothing at all where no review exists.
/// </summary>
/// <remarks>
/// Reading costs project visibility alone: whoever may see the artifact may see who reviewed it. A write's key is decided by
/// the review it names, so the review is resolved through its project first and an unknown id is a 404 before any key is
/// named: a verdict, a resolution and an assignment cost the subject's <c>*:review</c>, a comment <c>case:comment</c>.
/// A closed review takes no writes.
/// </remarks>
internal sealed partial class ReviewService(
    TcmsDbContext db,
    ProjectGate gate,
    ProjectSettingsService settings,
    IPeopleDirectory people,
    ITeamDirectory teams,
    IProjectAccess access,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<ReviewService> logger) : IReviewWriteService, IReviewLadder
{
    public async Task MovedAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        int versionNo,
        ReviewStanding to,
        Guid actorId,
        DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        using var activity = ProjectTelemetry.Source.StartActivity(ProjectTelemetry.ReviewTransitionSpan);
        var companyId = CompanyId;
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, actorId);
        var policy = await settings.EffectiveAsync(projectId, cancellationToken);
        var open = await OpenReviews(projectId, subjectType)
            .FirstOrDefaultAsync(review => review.SubjectId == subjectId, cancellationToken);
        var move = ReviewPolicy.Decide(to, open, policy.ReviewEnabledFor(subjectType), actorId);
        activity?.SetTag(TelemetryAttributes.Outcome, MoveName(move));
        var review = Apply(move, open, companyId, projectId, subjectType, subjectId, versionNo, policy, actorId, at);
        if (review is null)
        {
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
        ProjectTelemetry.ReviewTransitions.Add(1, new KeyValuePair<string, object?>(ProjectTelemetry.ToState, review.State));
        LogTransition(review.Id, review.State);
    }

    public async Task<string?> RefusesAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        ReviewStanding to,
        Guid actorId,
        CancellationToken cancellationToken) =>
        to != ReviewStanding.Approved
            ? null
            : (await RefusesEachAsync(projectId, subjectType, [subjectId], actorId, cancellationToken)).GetValueOrDefault(subjectId);

    public async Task<IReadOnlyDictionary<Guid, string>> RefusesEachAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        IReadOnlyCollection<Guid> subjectIds,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subjectIds);
        if (subjectIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var subjects = subjectIds.ToArray();
        var open = await OpenReviews(projectId, subjectType).AsNoTracking()
            .Where(review => subjects.Contains(review.SubjectId))
            .ToListAsync(cancellationToken);
        if (open.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var policy = await settings.EffectiveAsync(projectId, cancellationToken);
        var participations = await ParticipationsOf(open.Select(review => review.Id).ToArray()).ToListAsync(cancellationToken);
        return ReviewPolicy.Refusals(subjectType, open, participations, policy, actorId);
    }

    public async Task<bool> ReReviewOnEditAsync(Guid projectId, ReviewSubjectType subjectType, CancellationToken cancellationToken)
    {
        var policy = await settings.EffectiveAsync(projectId, cancellationToken);
        return policy.ReviewEnabledFor(subjectType) && policy.EditAfterApproval == EditAfterApprovalMode.ReReview;
    }

    /// <summary>A subject's reviews, newest first: null when the project is unreachable, empty when nobody ever submitted it.</summary>
    public async Task<IReadOnlyList<ReviewView>?> FindForSubjectAsync(
        Guid userId, Guid projectId, ReviewSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        if (await gate.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        var column = ReviewSubjectTypes.ColumnOf(subjectType);
        var reviews = await db.Set<ReviewEntity>().AsNoTracking()
            .Where(review => review.ProjectId == project.Id && review.SubjectType == column && review.SubjectId == subjectId)
            .OrderByDescending(review => review.CreatedAt).ThenByDescending(review => review.Id)
            .ToListAsync(cancellationToken);
        return await RenderAsync(reviews, cancellationToken);
    }

    /// <summary>
    /// One peer's verdict on an open review, appended to its trail. Only <c>LGTM</c> and <c>CHANGES_REQUESTED</c>: the binding
    /// verdicts are the ladder's, and accepting them here would be a cheaper door to the sign-off.
    /// </summary>
    public Task<ReviewWrite> RecordAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewParticipationBody? body, CancellationToken cancellationToken)
    {
        var verdict = ReviewPolicy.PeerVerdictOf(body?.Verdict);
        return OnReviewAsync(
            userId,
            projectId,
            reviewId,
            review => ReviewSubjectTypes.ReviewPermissionOf(review.Subject),
            review => AddVerdictAsync(userId, review, verdict, ReviewPolicy.RemarkOf(body?.Comment), cancellationToken),
            cancellationToken);
    }

    /// <summary>One remark on an open review, or a reply to a root of the same review.</summary>
    public Task<ReviewWrite> CommentAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewCommentBody? body, CancellationToken cancellationToken) =>
        OnReviewAsync(
            userId,
            projectId,
            reviewId,
            _ => ReviewSubjectTypes.CommentPermission,
            review => AddCommentAsync(userId, review, body, cancellationToken),
            cancellationToken);

    /// <summary>
    /// Marks a thread dealt with, or re-opens it — the reviewing tier's statement about progress, so it costs <c>*:review</c>.
    /// Only a root; asking for the state it is already in writes nothing, so the resolver stays whoever decided.
    /// </summary>
    public Task<ReviewWrite> ResolveCommentAsync(
        Guid userId,
        Guid projectId,
        Guid reviewId,
        Guid commentId,
        ReviewCommentResolutionBody? body,
        CancellationToken cancellationToken) =>
        OnReviewAsync(
            userId,
            projectId,
            reviewId,
            review => ReviewSubjectTypes.ReviewPermissionOf(review.Subject),
            review => ResolveAsync(userId, review, commentId, body, cancellationToken),
            cancellationToken);

    /// <summary>
    /// Asks a person or a team to review. Re-asking somebody already asked writes nothing and records no event, so the asker
    /// stays whoever asked first; the partial unique indexes are the backstop behind that check, not the check.
    /// </summary>
    public Task<ReviewWrite> AssignAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewAssignmentBody? body, CancellationToken cancellationToken) =>
        OnReviewAsync(
            userId,
            projectId,
            reviewId,
            review => ReviewSubjectTypes.ReviewPermissionOf(review.Subject),
            review => AddAssigneeAsync(userId, review, body, cancellationToken),
            cancellationToken);

    /// <summary>Withdraws a request: a hard delete, because a request is a worklist entry, not part of the record.</summary>
    public Task<ReviewWrite> UnassignAsync(
        Guid userId, Guid projectId, Guid reviewId, Guid assignmentId, CancellationToken cancellationToken) =>
        OnReviewAsync(
            userId,
            projectId,
            reviewId,
            review => ReviewSubjectTypes.ReviewPermissionOf(review.Subject),
            review => RemoveAssigneeAsync(review, assignmentId, cancellationToken),
            cancellationToken);

    private ReviewEntity? Apply(
        ReviewMove move,
        ReviewEntity? open,
        Guid companyId,
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        int versionNo,
        ReviewSettings policy,
        Guid actorId,
        DateTimeOffset at)
    {
        switch (move, open)
        {
            case (ReviewMove.Open, _):
                var opened = ReviewEntity.Open(
                    ids.NewId(), companyId, projectId, subjectType, subjectId, versionNo, policy.RequiredPeerReviews, actorId, at);
                db.Add(opened);
                return opened;
            case (ReviewMove.Approve, { } approved):
                approved.Approve(actorId, at);
                db.Add(ParticipationEntity.Of(
                    ids.NewId(), companyId, approved.Id, actorId, ReviewParticipationKinds.Approval, ReviewVerdicts.Approved, null, at));
                outbox.Record(
                    ReviewApprovedEvent.Aggregate,
                    approved.Id,
                    OutboxEvents.ReviewApproved,
                    new ReviewApprovedEvent(
                        ids.NewId(), approved.Id, projectId, subjectType, subjectId, approved.SubjectVersionNo, actorId, approved.CreatedBy));
                return approved;
            case (ReviewMove.Withdraw, { } withdrawn):
                withdrawn.Close(withdrawn: true);
                return withdrawn;
            case (ReviewMove.Reject, { } rejected):
                rejected.Close(withdrawn: false);
                db.Add(ParticipationEntity.Of(
                    ids.NewId(), companyId, rejected.Id, actorId, ReviewParticipationKinds.Approval, ReviewVerdicts.Rejected, null, at));
                return rejected;
            default:
                return null;
        }
    }

    private async Task<ReviewWrite> OnReviewAsync(
        Guid userId,
        Guid projectId,
        Guid reviewId,
        Func<ReviewEntity, string> permissionOf,
        Func<ReviewEntity, Task<ReviewWrite>> write,
        CancellationToken cancellationToken)
    {
        if (await gate.ReachableForWriteAsync(userId, projectId, cancellationToken) is not { } project
            || await db.Set<ReviewEntity>()
                .FirstOrDefaultAsync(review => review.Id == reviewId && review.ProjectId == project.Id, cancellationToken)
                is not { } review)
        {
            return new ReviewWrite.NotFound();
        }

        return await gate.HoldsAsync(userId, project.Id, RequiredPermission.OnProject(permissionOf(review)), cancellationToken)
            ? await write(review)
            : new ReviewWrite.Forbidden();
    }

    private async Task<ReviewWrite> AddVerdictAsync(
        Guid userId, ReviewEntity review, string? verdict, string? remark, CancellationToken cancellationToken)
    {
        if (verdict is null)
        {
            return Invalid("verdict", "Choose a verdict: LGTM or CHANGES_REQUESTED.");
        }

        if (ClosedRefusal(review) is { } closed)
        {
            return closed;
        }

        db.Add(ParticipationEntity.Of(
            ids.NewId(), CompanyId, review.Id, userId, ReviewParticipationKinds.PeerReview, verdict, remark, time.GetUtcNow()));
        outbox.Record(
            ReviewVerdictEvent.Aggregate,
            review.Id,
            ReviewPolicy.EventTypeOf(verdict),
            new ReviewVerdictEvent(
                ids.NewId(), review.Id, review.ProjectId, review.Subject, review.SubjectId, userId, review.CreatedBy, remark));
        await db.SaveChangesAsync(cancellationToken);
        LogVerdict(review.Id, verdict);
        return await RecordedAsync(review, cancellationToken);
    }

    private async Task<ReviewWrite> AddCommentAsync(
        Guid userId, ReviewEntity review, ReviewCommentBody? body, CancellationToken cancellationToken)
    {
        if (ClosedRefusal(review) is { } closed)
        {
            return closed;
        }

        var parent = body?.ParentId is { } parentId
            ? await db.Set<CommentEntity>()
                .FirstOrDefaultAsync(comment => comment.ReviewId == review.Id && comment.Id == parentId, cancellationToken)
            : null;
        switch (ReviewCommentEdit.Validate(body, parent))
        {
            case ReviewCommentEdit.Outcome.Valid { Edit: var edit }:
                db.Add(CommentEntity.Of(ids.NewId(), CompanyId, review.Id, edit.ParentId, edit.Body, userId, time.GetUtcNow()));
                await db.SaveChangesAsync(cancellationToken);
                return await RecordedAsync(review, cancellationToken);
            case ReviewCommentEdit.Outcome.Invalid { Errors: var errors }:
                return new ReviewWrite.Invalid(errors);
            default:
                throw new InvalidOperationException("Unmapped comment validation outcome.");
        }
    }

    private async Task<ReviewWrite> ResolveAsync(
        Guid userId, ReviewEntity review, Guid commentId, ReviewCommentResolutionBody? body, CancellationToken cancellationToken)
    {
        var comment = await db.Set<CommentEntity>()
            .FirstOrDefaultAsync(row => row.ReviewId == review.Id && row.Id == commentId, cancellationToken);
        if (comment is null)
        {
            return new ReviewWrite.NotFound();
        }

        if (ClosedRefusal(review) is { } closed)
        {
            return closed;
        }

        if (body?.Resolved is not { } resolved)
        {
            return Invalid("resolved", "Say whether the thread is resolved: true or false.");
        }

        if (!comment.IsRoot)
        {
            return Invalid("resolved", "Resolve the comment that started the thread, not a reply to it.");
        }

        if (comment.IsResolved != resolved)
        {
            comment.Resolve(resolved, userId, time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }

        return await RecordedAsync(review, cancellationToken);
    }

    private async Task<ReviewWrite> AddAssigneeAsync(
        Guid actorId, ReviewEntity review, ReviewAssignmentBody? body, CancellationToken cancellationToken)
    {
        if (ClosedRefusal(review) is { } closed)
        {
            return closed;
        }

        var reaches = body?.UserId is { } assigneeId && await access.CanViewAsync(assigneeId, review.ProjectId, cancellationToken);
        var team = await teams.FindAsync(CompanyId, body?.TeamId, cancellationToken);
        switch (ReviewAssigneeEdit.Validate(body, review, reaches, team))
        {
            case ReviewAssigneeEdit.Outcome.Valid { Edit: var edit }:
                if (await StoreAsync(actorId, review.Id, edit, cancellationToken))
                {
                    outbox.Record(
                        ReviewRequestedEvent.Aggregate,
                        review.Id,
                        OutboxEvents.ReviewRequested,
                        new ReviewRequestedEvent(
                            ids.NewId(), review.Id, review.ProjectId, review.Subject, review.SubjectId, edit.UserId, edit.TeamId, actorId));
                    await db.SaveChangesAsync(cancellationToken);
                    LogAssigned(review.Id, edit.TeamId is null ? "user" : "team");
                }

                return await RecordedAsync(review, cancellationToken);
            case ReviewAssigneeEdit.Outcome.Invalid { Errors: var errors }:
                return new ReviewWrite.Invalid(errors);
            default:
                throw new InvalidOperationException("Unmapped assignee validation outcome.");
        }
    }

    /// <summary>Adds the request unless it is already there; whether a row was added decides whether an event is recorded.</summary>
    private async Task<bool> StoreAsync(Guid actorId, Guid reviewId, ReviewAssigneeEdit edit, CancellationToken cancellationToken)
    {
        var assignments = db.Set<AssignmentEntity>().Where(row => row.ReviewId == reviewId);
        var now = time.GetUtcNow();
        if (edit.UserId is { } userId)
        {
            if (await assignments.AnyAsync(row => row.AssigneeUserId == userId, cancellationToken))
            {
                return false;
            }

            db.Add(AssignmentEntity.OfUser(ids.NewId(), CompanyId, reviewId, userId, actorId, now));
            return true;
        }

        var teamId = edit.TeamId.GetValueOrDefault();
        if (await assignments.AnyAsync(row => row.AssigneeTeamId == teamId, cancellationToken))
        {
            return false;
        }

        db.Add(AssignmentEntity.OfTeam(ids.NewId(), CompanyId, reviewId, teamId, actorId, now));
        return true;
    }

    private async Task<ReviewWrite> RemoveAssigneeAsync(ReviewEntity review, Guid assignmentId, CancellationToken cancellationToken)
    {
        var assignment = await db.Set<AssignmentEntity>()
            .FirstOrDefaultAsync(row => row.ReviewId == review.Id && row.Id == assignmentId, cancellationToken);
        if (assignment is null)
        {
            return new ReviewWrite.NotFound();
        }

        if (ClosedRefusal(review) is { } closed)
        {
            return closed;
        }

        db.Remove(assignment);
        await db.SaveChangesAsync(cancellationToken);
        return await RecordedAsync(review, cancellationToken);
    }

    private static ReviewWrite.Closed? ClosedRefusal(ReviewEntity review) =>
        review.IsOpen ? null : new ReviewWrite.Closed(ReviewPolicy.ClosedMessage(review.Subject));

    private static ReviewWrite.Invalid Invalid(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>> { [field] = [message] });

    private async Task<ReviewWrite> RecordedAsync(ReviewEntity review, CancellationToken cancellationToken) =>
        new ReviewWrite.Recorded((await RenderAsync([review], cancellationToken))[0]);

    private async Task<IReadOnlyList<ReviewView>> RenderAsync(IReadOnlyList<ReviewEntity> reviews, CancellationToken cancellationToken)
    {
        if (reviews.Count == 0)
        {
            return [];
        }

        var reviewIds = reviews.Select(review => review.Id).ToArray();
        var rows = new ReviewRows(
            reviews,
            await ParticipationsOf(reviewIds).ToListAsync(cancellationToken),
            await db.Set<CommentEntity>().AsNoTracking()
                .Where(row => reviewIds.Contains(row.ReviewId))
                .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken),
            await db.Set<AssignmentEntity>().AsNoTracking()
                .Where(row => reviewIds.Contains(row.ReviewId))
                .OrderBy(row => row.AssignedAt).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken));
        var peopleIds = rows.PeopleIds();
        var teamIds = rows.TeamIds();
        var resolvedPeople = peopleIds.Count == 0
            ? new Dictionary<Guid, UserRef>()
            : await people.ResolveAsync(CompanyId, peopleIds, cancellationToken);
        var resolvedTeams = teamIds.Count == 0
            ? new Dictionary<Guid, TeamRef>()
            : await teams.ResolveAsync(CompanyId, teamIds, cancellationToken);
        return ReviewRendering.Render(rows, resolvedPeople, resolvedTeams);
    }

    private IQueryable<ReviewEntity> OpenReviews(Guid projectId, ReviewSubjectType subjectType)
    {
        var column = ReviewSubjectTypes.ColumnOf(subjectType);
        return db.Set<ReviewEntity>()
            .Where(review => review.ProjectId == projectId && review.SubjectType == column && review.State == ReviewStates.InReview);
    }

    private IQueryable<ParticipationEntity> ParticipationsOf(Guid[] reviewIds) =>
        db.Set<ParticipationEntity>().AsNoTracking()
            .Where(row => reviewIds.Contains(row.ReviewId))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id);

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private static string MoveName(ReviewMove move) => move switch
    {
        ReviewMove.Nothing => "nothing",
        ReviewMove.Open => "opened",
        ReviewMove.Approve => "approved",
        ReviewMove.Withdraw => "withdrawn",
        ReviewMove.Reject => "rejected",
        _ => throw new ArgumentOutOfRangeException(nameof(move), move, "Unknown review move."),
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Review {ReviewId} moved to {State}")]
    private partial void LogTransition(Guid reviewId, string state);

    [LoggerMessage(Level = LogLevel.Information, Message = "Peer verdict {Verdict} recorded on review {ReviewId}")]
    private partial void LogVerdict(Guid reviewId, string verdict);

    [LoggerMessage(Level = LogLevel.Information, Message = "A {AssigneeKind} was asked to review {ReviewId}")]
    private partial void LogAssigned(Guid reviewId, string assigneeKind);
}
