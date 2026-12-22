using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Assist;

/// <summary>The AI work list, what a Member does to a job, and the gateway's three routes.</summary>
public static partial class AssistEndpoints
{
    private const string Jobs = "/projects/{projectId}/ai-jobs";
    private const string Job = Jobs + "/{jobId}";
    private const string JobsRoute = "/projects/{projectId:guid}/ai-jobs";
    private const string JobRoute = JobsRoute + "/{jobId:guid}";
    private const string GatewayModels = "/assist/gateway/models";
    private const string GatewayClaimPath = "/assist/gateway/jobs/claim";
    private const string GatewayResult = "/assist/gateway/leases/{leaseId}/result";

    private static void MapJobs(RouteGroupBuilder api)
    {
        api.MapGet(JobsRoute, ListJobsAsync).GateWhenAiIsOff(HttpMethods.Get, Jobs).RequirePermission("project:read");
        api.MapGet(JobRoute, ReadJobAsync).GateWhenAiIsOff(HttpMethods.Get, Job).RequirePermission("project:read");
        api.MapPost(JobRoute + "/cancel", CancelJobAsync)
            .GateWhenAiIsOff(HttpMethods.Post, Job + "/cancel").RequirePermission("project:contribute");
        api.MapPost(JobRoute + "/retry", RetryJobAsync)
            .GateWhenAiIsOff(HttpMethods.Post, Job + "/retry").RequirePermission("project:contribute");
        api.MapPost(JobRoute + "/claim", ClaimJobAsync)
            .GateWhenAiIsOff(HttpMethods.Post, Job + "/claim").RequireSession().RequirePermission("project:contribute");
    }

    private static void MapGateway(RouteGroupBuilder api)
    {
        api.MapGet(GatewayModels, Models)
            .GateWhenAiIsOff(HttpMethods.Get, GatewayModels).AddEndpointFilter<GatewaySecretGate>();
        api.MapPost(GatewayClaimPath, ClaimNextAsync)
            .GateWhenAiIsOff(HttpMethods.Post, GatewayClaimPath).AddEndpointFilter<GatewaySecretGate>();
        api.MapPost(GatewayResult, ReportAsync)
            .GateWhenAiIsOff(HttpMethods.Post, GatewayResult).AddEndpointFilter<GatewaySecretGate>();
    }

    internal static async Task<IResult> ListJobsAsync(
        Guid projectId, string? state, string? kind, Guid? subjectId, int? page, int? size, AiJobReader reader,
        CancellationToken cancellationToken)
    {
        AiJobState? wanted = null;
        if (state is not null)
        {
            if (!Enum.TryParse<AiJobState>(state, ignoreCase: false, out var parsed) || parsed.ToString() != state)
            {
                return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["state"] = [$"Choose one of {string.Join(", ", Enum.GetNames<AiJobState>())}."],
                });
            }

            wanted = parsed;
        }

        return Results.Ok(await reader.ListAsync(projectId, wanted, kind, subjectId, page, size, cancellationToken));
    }

    internal static async Task<IResult> ReadJobAsync(
        Guid projectId, Guid jobId, AiJobReader reader, CancellationToken cancellationToken) =>
        await reader.FindAsync(projectId, jobId, cancellationToken) is { } job ? Results.Ok(job) : Results.NotFound();

    internal static async Task<IResult> CancelJobAsync(
        Guid projectId, Guid jobId, HttpContext http, AiJobService jobs, CancellationToken cancellationToken) =>
        Answer(
            await jobs.CancelAsync(http.User.UserId(), projectId, jobId, cancellationToken),
            ProblemResults.Conflict("That job has ended", "Only a waiting or running job can be cancelled."));

    internal static async Task<IResult> RetryJobAsync(
        Guid projectId, Guid jobId, HttpContext http, AiJobService jobs, CancellationToken cancellationToken) =>
        Answer(
            await jobs.RetryAsync(http.User.UserId(), projectId, jobId, cancellationToken),
            ProblemResults.Conflict(
                "That job cannot be retried", "Only a failed job can be retried, and not while the same work is already open."));

    internal static async Task<IResult> ClaimJobAsync(
        Guid projectId, Guid jobId, HttpContext http, AiJobService jobs, CancellationToken cancellationToken) =>
        Answer(await jobs.ClaimAsync(http.User.UserId(), projectId, jobId, cancellationToken), ProblemResults.JobNotClaimable());

    internal static IResult Models(IOptions<AssistOptions> options) => Results.Ok(ModelsOf(options.Value));

    internal static async Task<IResult> ClaimNextAsync(GatewayClaim claim, CancellationToken cancellationToken) =>
        await claim.NextAsync(cancellationToken) is { } job ? Results.Ok(job) : Results.NoContent();

    internal static async Task<IResult> ReportAsync(
        string leaseId, AiJobResultBody body, GatewayReport reports, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(leaseId, out var lease))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["leaseId"] = ["This is not a lease id."],
            });
        }

        var (report, errors) = AiRunReport.Validate(body);
        if (report is null)
        {
            return ProblemResults.BadRequest(errors);
        }

        return await reports.RecordAsync(lease, report, cancellationToken) switch
        {
            AiReportOutcome.Recorded => Results.NoContent(),
            AiReportOutcome.Cancelled => ProblemResults.Conflict("That job was cancelled", "Its tokens were counted."),
            _ => Results.NotFound(),
        };
    }

    private static IResult Answer(AiJobWrite outcome, ProblemResult refusal) => outcome switch
    {
        AiJobWrite.Written written => Results.Ok(written.View),
        AiJobWrite.Claimed claimed => Results.Ok(claimed.Run),
        AiJobWrite.Missing => Results.NotFound(),
        AiJobWrite.Refused => refusal,
        _ => throw new InvalidOperationException($"Unmapped job outcome {outcome.GetType().Name}."),
    };
}
