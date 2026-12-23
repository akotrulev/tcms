using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/issues/{key}/test-cases</c> and <c>/projects/{projectId}/case-verifications</c> — the Java
/// <c>VerificationController</c>: one fact read from two ends.
/// </summary>
public static class VerificationEndpoints
{
    private const string IssueCases = "/issues/{key}/test-cases";
    private const string MayNotRead = "You do not have permission to read this project's issues.";
    private const string MayNotEdit = "You do not have permission to edit issues in this project.";

    public static RouteGroupBuilder MapVerificationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(IssueCases, ListAsync);
        api.MapPut(IssueCases, ReplaceAsync);
        api.MapPost(IssueCases, AddAsync);
        api.MapGet("/projects/{projectId}/case-verifications", VerificationsInAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        string key, HttpContext http, IVerificationService verifications, CancellationToken cancellationToken) =>
        Read(await verifications.ListAsync(http.User.UserId(), key, cancellationToken));

    internal static async Task<IResult> VerificationsInAsync(
        Guid projectId, HttpContext http, IVerificationService verifications, CancellationToken cancellationToken) =>
        Read(await verifications.VerificationsInAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> ReplaceAsync(
        string key,
        IssueTestCasesBody body,
        HttpContext http,
        IVerificationService verifications,
        CancellationToken cancellationToken)
    {
        var input = new IssueTestCasesInput(body.CaseIds ?? []);
        return Written(await verifications.ReplaceAsync(http.User.UserId(), key, input, cancellationToken));
    }

    internal static async Task<IResult> AddAsync(
        string key,
        IssueTestCasesBody body,
        HttpContext http,
        IVerificationService verifications,
        CancellationToken cancellationToken)
    {
        var input = new IssueTestCasesInput(body.CaseIds ?? []);
        return Written(await verifications.AddAsync(http.User.UserId(), key, input, cancellationToken));
    }

    private static IResult Written(TrackerGate<VerificationOutcome> gate) => gate switch
    {
        TrackerGate<VerificationOutcome>.Allowed allowed => allowed.Value switch
        {
            VerificationOutcome.Replaced replaced => Results.Ok(replaced.Views),
            VerificationOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            VerificationOutcome.Stale => ProblemResults.Stale("issue"),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<VerificationOutcome>.Denied => ProblemResults.Forbidden(MayNotEdit),
        _ => Results.NotFound(),
    };

    private static IResult Read<T>(TrackerGate<T> gate) => gate switch
    {
        TrackerGate<T>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<T>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };
}
