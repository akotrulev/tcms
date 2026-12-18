namespace Tcms.Execution.Persistence;

public sealed partial class StepOutcome
{
    /// <summary>The first verdict on one step of an execution. A null status or comment is a step left unmarked in that respect.</summary>
    internal static StepOutcome Record(Guid id, Guid companyId, Guid executionId, Guid stepId, Guid? statusId, string? comment) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ExecutionId = executionId,
            StepId = stepId,
            StatusId = statusId,
            Comment = comment,
        };

    internal void Amend(Guid? statusId, string? comment)
    {
        StatusId = statusId;
        Comment = comment;
    }
}
