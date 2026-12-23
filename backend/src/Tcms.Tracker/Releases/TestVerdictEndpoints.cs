using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases;

/// <summary><c>/releases/{releaseId}/issues/{key}</c>'s <c>verdict</c> and <c>verdicts</c> (plan 043).</summary>
public static class TestVerdictEndpoints
{
    private const string OneIssue = "/releases/{releaseId}/issues/{key}";
    private const string MayNotRecord = "You do not have permission to record test verdicts in this project.";

    public static RouteGroupBuilder MapTestVerdictEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut(OneIssue + "/verdict", RecordAsync);
        api.MapDelete(OneIssue + "/verdict", ClearAsync);
        api.MapGet(OneIssue + "/verdicts", ListAsync);
        return api;
    }

    internal static async Task<IResult> RecordAsync(
        Guid releaseId,
        string key,
        TestVerdictBody? body,
        HttpContext http,
        TestVerdictService verdicts,
        CancellationToken cancellationToken) =>
        Answer(await verdicts.RecordAsync(http.User.UserId(), releaseId, key, body, cancellationToken));

    internal static async Task<IResult> ClearAsync(
        Guid releaseId,
        string key,
        Guid? replaces,
        HttpContext http,
        TestVerdictService verdicts,
        CancellationToken cancellationToken) =>
        Answer(await verdicts.ClearAsync(http.User.UserId(), releaseId, key, replaces, cancellationToken));

    internal static async Task<IResult> ListAsync(
        Guid releaseId, string key, HttpContext http, TestVerdictService verdicts, CancellationToken cancellationToken) =>
        Answer(await verdicts.ListAsync(http.User.UserId(), releaseId, key, cancellationToken));

    internal static IResult Answer(TrackerGate<TestVerdictOutcome> gate) => gate switch
    {
        TrackerGate<TestVerdictOutcome>.Allowed allowed => allowed.Value switch
        {
            TestVerdictOutcome.Recorded recorded => Results.Ok(recorded.View),
            TestVerdictOutcome.Listed listed => Results.Ok(listed.Verdicts),
            TestVerdictOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            TestVerdictOutcome.PersonRequired => ProblemResults.PersonRequired(),
            TestVerdictOutcome.NotCut => ProblemResults.ReleaseNotCut(),
            TestVerdictOutcome.Frozen frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
            TestVerdictOutcome.NotAReleaseIssue => ProblemResults.NotAReleaseIssue(),
            TestVerdictOutcome.NotTheIssuesRun => ProblemResults.NotTheIssuesRun(),
            TestVerdictOutcome.CheckChanged => ProblemResults.CheckChanged(),
            TestVerdictOutcome.NotFound => Results.NotFound(),
            TestVerdictOutcome.Stale => ProblemResults.Stale("issue"),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<TestVerdictOutcome>.Denied => ProblemResults.Forbidden(MayNotRecord),
        _ => Results.NotFound(),
    };
}
