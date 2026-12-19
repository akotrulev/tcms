using Tcms.Integration.Notifications;
using Tcms.Project;

namespace Tcms.Integration.UnitTests.Notifications;

internal static class Payloads
{
    public static readonly Guid Id = new("b9000000-0000-4000-8000-000000000001");

    public static readonly Guid Project = new("f1000000-0000-4000-8000-000000000002");

    public static RunCompletedPayload Run(int passed = 9, int failed = 3, int blocked = 1, int total = 15) =>
        new(Id, Id, "RUN-14", "Regression 4.3", Project, "COMPLETED", passed, failed, blocked, total);

    public static ReviewRequestedPayload Requested(ReviewSubjectType type = ReviewSubjectType.Case, Guid? user = null, Guid? team = null) =>
        new(Id, Id, Project, type, Id, user, team, Id);

    public static ReviewVerdictPayload Verdict(
        ReviewSubjectType type = ReviewSubjectType.Case, string? comment = null, Guid? submittedBy = null) =>
        new(Id, Id, Project, type, Id, Id, submittedBy, comment);

    public static ReviewApprovedPayload Approved(ReviewSubjectType type = ReviewSubjectType.Plan, int version = 2) =>
        new(Id, Id, Project, type, Id, version, Id, null);
}
