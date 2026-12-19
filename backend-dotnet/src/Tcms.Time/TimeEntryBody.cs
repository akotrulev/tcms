namespace Tcms.Time;

/// <summary>
/// <c>TimeEntryInput</c> with every member nullable, so that an absent one is told from a zero and answered under its own field.
/// </summary>
internal sealed record TimeEntryBody(string? SubjectType, string? IssueKey, DateOnly? SpentOn, double? Hours, string? Note)
{
    /// <summary>Whether <see cref="SubjectType"/> is absent or one the contract lists, spelt exactly.</summary>
    public bool HasReadableSubjectType() =>
        SubjectType is null || Enum.GetNames<Tcms.Http.Contract.TimeSubjectType>().Contains(SubjectType, StringComparer.Ordinal);
}
