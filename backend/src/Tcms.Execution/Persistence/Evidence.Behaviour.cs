namespace Tcms.Execution.Persistence;

public sealed partial class Evidence
{
    /// <summary>A file on an execution, or on one step's result when <paramref name="stepResultId"/> names one.</summary>
    internal static Evidence Attach(
        Guid id,
        Guid companyId,
        Guid executionId,
        Guid? stepResultId,
        Guid attachmentId,
        string? caption,
        Guid userId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ExecutionId = executionId,
            StepResultId = stepResultId,
            AttachmentId = attachmentId,
            Caption = caption,
            CreatedBy = userId,
            CreatedAt = now.UtcDateTime,
        };
}
