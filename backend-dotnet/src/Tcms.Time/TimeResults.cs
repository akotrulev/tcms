using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Time;

/// <summary>The one mapping of <see cref="TimeOutcome{T}"/> onto a response.</summary>
internal static class TimeResults
{
    /// <param name="forbidden">The 403's sentence, in the words of what the caller tried to do.</param>
    /// <param name="status">The status of a written value: 200, or 201 for a create.</param>
    public static IResult Answer<T>(TimeOutcome<T> outcome, string forbidden, int status = StatusCodes.Status200OK) => outcome switch
    {
        TimeOutcome<T>.Written written => Results.Json(written.Value, statusCode: status),
        TimeOutcome<T>.Removed => Results.NoContent(),
        TimeOutcome<T>.Forbidden => ProblemResults.Forbidden(forbidden),
        TimeOutcome<T>.Missing => Results.NotFound(),
        TimeOutcome<T>.Invalid invalid => ProblemResults.BadRequest(
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [invalid.Field] = [invalid.Message] }),
        TimeOutcome<T>.Conflict conflict => ProblemResults.Conflict(conflict.Title, conflict.Detail),
        TimeOutcome<T>.Stale stale => ProblemResults.Stale(stale.Noun),
        _ => throw new InvalidOperationException($"Unmapped time outcome {outcome.GetType().Name}."),
    };
}
