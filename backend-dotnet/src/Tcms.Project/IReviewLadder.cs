namespace Tcms.Project;

/// <summary>
/// What the three status ladders ask of the review record — the half of the Java <c>ReviewService</c> that
/// <c>repository</c>'s suite and case ladders (plan 027) and <c>execution</c>'s plan ladder (028) call, and documentation's
/// page ladder (029). Declared public because those modules cannot see <c>Tcms.Project</c>'s internals; implemented by
/// <see cref="ReviewService"/>, the same service the review endpoints use, so a ladder and an endpoint read one policy.
/// </summary>
/// <remarks>
/// Every call runs in the scope's company and inside the caller's unit of work: a ladder that opened a transaction on the
/// scope's <c>TcmsDbContext</c> commits the review row and the status change together, or neither.
/// </remarks>
public interface IReviewLadder
{
    /// <summary>
    /// Told where an artifact just landed, after its status is written: into review opens a review pinned to
    /// <paramref name="versionNo"/> (unless the project opted out or one is open); out of review closes the open one as
    /// approved, withdrawn (its submitter took it back) or rejected (anybody else did). An approval records
    /// <c>review.approved</c>.
    /// </summary>
    /// <param name="actorId">The authenticated caller, never a request field.</param>
    Task MovedAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        int versionNo,
        ReviewStanding to,
        Guid actorId,
        DateTimeOffset at,
        CancellationToken cancellationToken);

    /// <summary>
    /// Whether the project's policy refuses a move the ladder would otherwise allow, asked before the ladder writes anything:
    /// the sentence to refuse with, or null. Only an approval can be refused.
    /// </summary>
    Task<string?> RefusesAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        ReviewStanding to,
        Guid actorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="RefusesAsync"/> over many subjects in two queries, for a bulk move: only the refused subjects, keyed by id,
    /// each with its sentence.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> RefusesEachAsync(
        Guid projectId,
        ReviewSubjectType subjectType,
        IReadOnlyCollection<Guid> subjectIds,
        Guid actorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Whether an edit to an approved artifact of <paramref name="subjectType"/> returns it to draft (§6g's
    /// <c>RE_REVIEW</c>); false wherever the project does not review that type at all.
    /// </summary>
    Task<bool> ReReviewOnEditAsync(Guid projectId, ReviewSubjectType subjectType, CancellationToken cancellationToken);
}
