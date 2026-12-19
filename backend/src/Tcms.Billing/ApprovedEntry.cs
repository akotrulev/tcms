namespace Tcms.Billing;

/// <summary>One approved hour against an issue, as ids. <c>ApprovedAt</c> and <c>ApprovedBy</c> are the decision on the person's period.</summary>
internal sealed record ApprovedEntry(
    Guid TimeEntryId,
    Guid PersonId,
    Guid ProjectId,
    Guid SubjectId,
    DateOnly SpentOn,
    decimal Hours,
    DateTime? ApprovedAt,
    Guid? ApprovedBy);
