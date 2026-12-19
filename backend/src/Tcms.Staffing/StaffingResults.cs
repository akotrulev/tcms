using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Staffing;

/// <summary>The one mapping of <see cref="StaffingOutcome{T}"/> onto a response.</summary>
internal static class StaffingResults
{
    /// <param name="forbidden">The 403's sentence, in the words of what the caller tried to do.</param>
    /// <param name="status">The status of a written value: 200, or 201 for a create.</param>
    public static IResult Answer<T>(StaffingOutcome<T> outcome, string forbidden, int status = StatusCodes.Status200OK) =>
        outcome switch
        {
            StaffingOutcome<T>.Written written => Results.Json(written.Value, statusCode: status),
            StaffingOutcome<T>.Removed => Results.NoContent(),
            StaffingOutcome<T>.Forbidden => ProblemResults.Forbidden(forbidden),
            StaffingOutcome<T>.Missing => Results.NotFound(),
            StaffingOutcome<T>.Invalid invalid => Refused(invalid.Field, invalid.Message),
            StaffingOutcome<T>.Conflict conflict => ProblemResults.Conflict(conflict.Title, conflict.Detail),
            StaffingOutcome<T>.Stale stale => ProblemResults.Stale(stale.Noun),
            _ => throw new InvalidOperationException($"Unmapped staffing outcome {outcome.GetType().Name}."),
        };

    /// <summary>A 400 naming one field.</summary>
    public static ProblemResult Refused(string field, string message) => ProblemResults.BadRequest(
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
}
