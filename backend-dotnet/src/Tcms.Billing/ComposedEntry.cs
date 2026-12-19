namespace Tcms.Billing;

/// <summary>
/// One hour behind a line, with every name resolved: what a draft shows now, and what an issue copies. <c>ApprovedBy</c> is who
/// decided that person's period, not who has authority over this project (019 D-f).
/// </summary>
internal sealed record ComposedEntry(
    Guid TimeEntryId,
    DateOnly SpentOn,
    decimal Hours,
    string PersonName,
    string? SubjectKey,
    string? SubjectTitle,
    DateTime ApprovedAt,
    string ApprovedBy);
