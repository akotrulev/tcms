using System.Text.Json.Nodes;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>
/// The trail of a change of assignee — the Java <c>ExecutionAssignmentAudit</c>. A single assignment and a row of a bulk one
/// read the same, so one query answers "who took this off them".
/// </summary>
internal static class AssignmentAudit
{
    public const string TargetType = "TEST_EXECUTION";

    public static AuditEventEntity Row(
        Guid id, TestExecutionRow execution, Guid userId, Guid? tokenId, Guid? from, Guid? to, DateTimeOffset now) =>
        AuditEventEntity.Record(
            id, execution.CompanyId, execution.ProjectId, userId, tokenId,
            to is null ? "execution.unassigned" : "execution.assigned", TargetType, [execution.Id],
            new JsonObject { ["from"] = from?.ToString("D"), ["to"] = to?.ToString("D") }.ToJsonString(), now);
}
