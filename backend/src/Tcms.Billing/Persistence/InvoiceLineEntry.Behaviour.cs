namespace Tcms.Billing.Persistence;

/// <summary>
/// The Java <c>InvoiceLineEntry</c>'s factory: a copy of one hour and its approval, never a join, so that an issued invoice still
/// reads after the person leaves or the issue is deleted.
/// </summary>
public sealed partial class InvoiceLineEntry
{
    public static InvoiceLineEntry Snapshot(
        Guid id,
        Guid companyId,
        Guid invoiceLineId,
        Guid timeEntryId,
        DateOnly spentOn,
        decimal hours,
        string personName,
        string? subjectKey,
        string? subjectTitle,
        DateTime approvedAt,
        string approvedBy,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            InvoiceLineId = invoiceLineId,
            TimeEntryId = timeEntryId,
            SpentOn = spentOn,
            Hours = hours,
            PersonName = personName,
            SubjectKey = subjectKey,
            SubjectTitle = subjectTitle,
            ApprovedAt = approvedAt,
            ApprovedBy = approvedBy,
            CreatedAt = now.UtcDateTime,
        };
}
