namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ReviewParticipation</c>'s factory. Append-only: somebody who requests changes and later relents leaves both
/// rows, in order, which is the fact a review trail is kept for.
/// </summary>
public sealed partial class ReviewParticipation
{
    /// <param name="kind">A <see cref="ReviewParticipationKinds"/> value.</param>
    /// <param name="verdict">A <see cref="ReviewVerdicts"/> value.</param>
    public static ReviewParticipation Of(
        Guid id, Guid companyId, Guid reviewId, Guid userId, string kind, string verdict, string? comment, DateTimeOffset at) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReviewId = reviewId,
            UserId = userId,
            Kind = kind,
            Verdict = verdict,
            Comment = comment,
            CreatedAt = at.UtcDateTime,
        };
}
