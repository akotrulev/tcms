using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>The mark a read of a release puts on an issue a run reported on (plan 045). Pure.</summary>
internal static class RunMarkRules
{
    /// <summary>
    /// The newest finished run that reported on the issue, with what waits now: the newest held outcome that no answer and no
    /// later run ended, so a newer "not tested" leaves an earlier wait standing. Null when no finished run reported on it.
    /// </summary>
    /// <param name="reports">What each finished run of the release reported on the issue.</param>
    /// <param name="answeredAt">When the issue's newest verdict or clear of the release was recorded, or null.</param>
    public static RunMark? Of(IReadOnlyCollection<RunReport> reports, DateTime? answeredAt)
    {
        ArgumentNullException.ThrowIfNull(reports);
        if (reports.MaxBy(report => report.Reported.FinishedAt) is not { } newest)
        {
            return null;
        }

        var reported = reports.Select(report => report.Reported).ToList();
        var held = reports
            .Where(report => report.Reported.Waiting is not null
                && !RunRecordingRules.IsResolved(report.Reported, reported, answeredAt))
            .OrderByDescending(report => report.Reported.FinishedAt)
            .ToList();
        var failed = held.FirstOrDefault(
            report => report.Reported.Result == RunIssueResult.FAIL && report.RunId != newest.RunId);
        return new RunMark(
            @checked: newest.Checked,
            failedRun: failed is null ? null : new Http.Contract.RunRef(failed.Number, failed.RunId),
            number: newest.Number,
            result: newest.Reported.Result,
            runId: newest.RunId,
            waiting: held.FirstOrDefault()?.Reported.Waiting);
    }
}
