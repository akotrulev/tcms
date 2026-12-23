using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>A run mark without its ids, which a test names apart: the run's number, the outcome, why it waits and the earlier failed run.</summary>
public sealed record RunRdMarked(int Number, RunIssueResult Result, CheckedSurface? Checked, RunWaitingReason? Waiting, int? FailedRun);

/// <summary>A release area's owner and its runs.</summary>
public sealed record RunRdArea(Guid? Owner, int RunCount, bool Running);

/// <summary>One test under one check of a pack, without the runbook test's id.</summary>
public sealed record RunRdCarrier(string Key, RunResultOutcome? Outcome, Guid? RunId, int? RunNumber);

/// <summary>What a run's evidence or a verdict's run says of one result.</summary>
public sealed record RunRdEvidence(Guid RunId, int Number, string Test, string Observed, Guid FileId, string Filename);

/// <summary>Turns the reads into the values the tests compare.</summary>
public static class RunRdViews
{
    public static RunRdMarked? Marked(RunMark? run) =>
        run is null ? null : new RunRdMarked(run.Number, run.Result, run.Checked, run.Waiting, run.FailedRun?.Number);

    public static RunRdArea Area(ReleaseContents contents, Guid? areaId, int part)
    {
        ArgumentNullException.ThrowIfNull(contents);
        var area = contents.ReleaseAreas.Single(found => found.AreaId == areaId && found.Part == part);
        return new RunRdArea(area.Owner?.Id, area.RunCount, area.Running);
    }

    public static IReadOnlyList<RunRdCarrier> Carriers(PackIssue issue, RunRdCheck check)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(check);
        return issue.Checks.Single(found => found.CheckId == check.Id).Tests
            .Select(test => new RunRdCarrier(test.Key, test.Outcome, test.RunId, test.RunNumber))
            .ToList();
    }

    /// <summary>One row for each file of each result of a verdict's run; none when the verdict has no run evidence.</summary>
    public static IReadOnlyList<RunRdEvidence> Evidence(TestVerdict? verdict)
    {
        var evidence = verdict?.RunEvidence;
        return evidence is null
            ? []
            : evidence.Results
                .SelectMany(result => result.Attachments.Select(file => new RunRdEvidence(
                    evidence.RunId, evidence.Number, result.Key, result.Observed, file.Id, file.Filename)))
                .ToList();
    }
}
