namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>CaseFlake</c>'s authored half: the only writer of its four quarantine columns. The derived half (executions, score, cells)
/// belongs to the health recompute and is never touched here.
/// </summary>
public sealed partial class CaseFlake
{
    /// <summary>
    /// A row with no evidence: the derived columns take their defaults, which already mean "we cannot say", and the next recompute fills
    /// them in without touching the decision recorded here.
    /// </summary>
    internal static CaseFlake Unscored(Guid caseId, Guid companyId, Guid projectId, DateTimeOffset now) =>
        new()
        {
            CaseId = caseId,
            CompanyId = companyId,
            ProjectId = projectId,
            Executions = 0,
            Transitions = 0,
            Alternations = 0,
            Cells = 0,
            FlakeScore = null,
            ComputedAt = now.UtcDateTime,
            Quarantined = false,
        };

    internal void Quarantine(string reason, Guid by, DateTimeOffset at)
    {
        Quarantined = true;
        QuarantineReason = reason;
        QuarantinedBy = by;
        QuarantinedAt = at.UtcDateTime;
    }

    /// <summary>Clears all four authored columns: a release that kept the reason would show it beside a case no longer excluded.</summary>
    internal void Release()
    {
        Quarantined = false;
        QuarantineReason = null;
        QuarantinedBy = null;
        QuarantinedAt = null;
    }
}
