using Tcms.Http.Contract;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;

namespace Tcms.Tracker.UnitTests.Workflow;

/// <summary>Submitted and stored statuses with everything a test does not care about held still.</summary>
internal static class WorkflowFixtures
{
    public static readonly Guid First = new("00000000-0000-7000-8000-000000000001");
    public static readonly Guid Second = new("00000000-0000-7000-8000-000000000002");
    public static readonly Guid Third = new("00000000-0000-7000-8000-000000000003");

    public static SubmittedStatus Submitted(string name, IssueStatusKind kind = IssueStatusKind.NOT_STARTED, bool blocking = false) =>
        new(null, name, kind, 0, blocking);

    public static WorkflowSubmission Document(params SubmittedStatus[] statuses) => new(statuses, [], []);

    public static IssueStatusRow Status(
        Guid id, string name, IssueStatusKind kind = IssueStatusKind.IN_PROGRESS, bool blocking = false) =>
        IssueStatusRow.Create(id, default, default, name, kind, 0, blocking);
}
