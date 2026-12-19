using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Billing;

/// <summary>The one mapping of <see cref="BillingOutcome{T}"/> onto a response — the Java <c>BillingResponses</c>.</summary>
internal static class BillingResults
{
    /// <param name="forbidden">The 403's sentence, in the words of what the caller tried to do.</param>
    /// <param name="status">The status of a written value: 200, or 201 for a create.</param>
    public static IResult Answer<T>(BillingOutcome<T> outcome, string forbidden, int status = StatusCodes.Status200OK) =>
        outcome switch
        {
            BillingOutcome<T>.Written written => Results.Json(written.Value, statusCode: status),
            BillingOutcome<T>.Removed => Results.NoContent(),
            BillingOutcome<T>.Forbidden => ProblemResults.Forbidden(forbidden),
            BillingOutcome<T>.Missing => Results.NotFound(),
            BillingOutcome<T>.Invalid invalid => ProblemResults.BadRequest(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [invalid.Field] = [invalid.Message] }),
            BillingOutcome<T>.Conflict conflict => ProblemResults.Conflict(conflict.Title, conflict.Detail),
            BillingOutcome<T>.Stale stale => ProblemResults.Stale(stale.Noun),
            _ => throw new InvalidOperationException($"Unmapped billing outcome {outcome.GetType().Name}."),
        };
}
