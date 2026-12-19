using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Time;

/// <summary>A time entry body that may be written: the rules a request passes before anything is read.</summary>
/// <param name="IssueKey">Stripped; set only for an <c>ISSUE</c> entry, and always for one.</param>
/// <param name="Hours">At the column's two places.</param>
internal sealed record TimeEntryEdit(TimeSubjectType SubjectType, string? IssueKey, DateOnly SpentOn, decimal Hours, string? Note)
{
    private const decimal MinHours = 0.25m;
    private const decimal MaxHours = 24m;

    private const string OutOfRange =
        "Between 0.25 and 24 hours. A quarter of an hour is the smallest unit this product records, and a day is the largest.";

    /// <summary>The first thing wrong with the body, as its field and sentence, or the edit. One of the two is null.</summary>
    public static (TimeEntryEdit? Edit, (string Field, string Message)? Refusal) Validate(TimeEntryBody body)
    {
        if (body.SubjectType is null)
        {
            return Refused("subjectType",
                "Say what these hours were spent on — an issue, a meeting, leave, training or internal work.");
        }

        if (body.SpentOn is not { } spentOn)
        {
            return Refused("spentOn", "An entry needs the day it was worked. The period it belongs to is derived from it.");
        }

        var subjectType = Enum.Parse<TimeSubjectType>(body.SubjectType);
        var onIssue = subjectType == TimeSubjectType.ISSUE;
        var keyed = !string.IsNullOrWhiteSpace(body.IssueKey);
        if (onIssue && !keyed)
        {
            return Refused("issueKey", "An entry logged against an issue needs that issue's key.");
        }

        if (!onIssue && keyed)
        {
            return Refused("issueKey",
                "Only an ISSUE entry names an issue. A meeting, leave, training and internal work belong to the person and to "
                + "no issue at all.");
        }

        if (body.Hours is not { } sent)
        {
            return Refused("hours", "An entry needs a number of hours.");
        }

        // The wide bound first: FromDouble throws past decimal's range, where the Java's BigDecimal answers the range error.
        if (sent is not (>= 0 and <= 25))
        {
            return Refused("hours", OutOfRange);
        }

        var hours = TcmsDecimal.HalfUp(TcmsDecimal.FromDouble(sent), 2);
        if (hours is < MinHours or > MaxHours)
        {
            return Refused("hours", OutOfRange);
        }

        var note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim();
        return (new TimeEntryEdit(subjectType, onIssue ? body.IssueKey!.Trim() : null, spentOn, hours, note), null);
    }

    private static (TimeEntryEdit?, (string, string)?) Refused(string field, string message) => (null, (field, message));
}
