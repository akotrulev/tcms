namespace Tcms.Project.Persistence;

/// <summary>
/// <c>review_participation.verdict</c> as stored — the Java <c>ReviewParticipation.Verdict</c>. A peer says
/// <see cref="Lgtm"/> or <see cref="ChangesRequested"/>; the two binding verdicts are the ladder's. The wire enum is
/// <see cref="Http.Contract.ReviewVerdict"/>.
/// </summary>
public static class ReviewVerdicts
{
    public const string Lgtm = "LGTM";

    public const string ChangesRequested = "CHANGES_REQUESTED";

    public const string Rejected = "REJECTED";

    public const string Approved = "APPROVED";
}
