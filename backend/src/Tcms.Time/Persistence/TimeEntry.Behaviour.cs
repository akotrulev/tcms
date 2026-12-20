namespace Tcms.Time.Persistence;

/// <summary>The Java <c>TimeEntry</c>'s factory and its one mutator.</summary>
public sealed partial class TimeEntry
{
    /// <param name="companyId">The open company, never a request value.</param>
    /// <param name="personId">The caller: nobody logs another person's hours.</param>
    internal static TimeEntry Log(
        Guid id, Guid companyId, Guid periodId, Guid personId, TimeEntryEdit edit, IssueSubject? subject, DateTimeOffset now)
    {
        var entry = new TimeEntry
        {
            Id = id,
            CompanyId = companyId,
            PeriodId = periodId,
            PersonId = personId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = personId,
        };
        entry.Set(edit, subject, personId, now);
        return entry;
    }

    /// <summary>A whole-body replacement. The period is not among what it may move.</summary>
    internal void Amend(TimeEntryEdit edit, IssueSubject? subject, Guid by, DateTimeOffset now)
    {
        Set(edit, subject, by, now);
        LockVersion++;
    }

    private void Set(TimeEntryEdit edit, IssueSubject? subject, Guid by, DateTimeOffset now)
    {
        SubjectType = edit.SubjectType.ToString();
        SubjectId = subject?.IssueId;
        ProjectId = subject?.ProjectId;
        SpentOn = edit.SpentOn;
        Hours = edit.Hours;
        Note = edit.Note;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = by;
    }
}
