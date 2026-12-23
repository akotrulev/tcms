using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.Persistence;

/// <summary>Written when a run is finished; a person confirms or corrects it afterwards.</summary>
public sealed partial class RunbookRunAssumption
{
    internal static RunbookRunAssumption Of(Guid id, Guid companyId, Guid runId, Guid? issueId, AssumptionContent content) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            RunId = runId,
            IssueId = issueId,
            Question = content.Question,
            Assumed = content.Assumed,
            Answer = content.Answer,
        };

    /// <summary>Saying it again replaces who, when and the correction.</summary>
    /// <param name="correction">The person's ruling, or null when the assumption was right.</param>
    internal void Confirm(Guid userId, string? correction, DateTimeOffset now)
    {
        ConfirmedBy = userId;
        ConfirmedAt = now.UtcDateTime;
        Correction = correction;
    }
}
