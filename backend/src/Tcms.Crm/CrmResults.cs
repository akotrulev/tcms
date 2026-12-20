using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Crm;

/// <summary>The one mapping of <see cref="CrmOutcome{T}"/> onto a response.</summary>
internal static class CrmResults
{
    /// <param name="forbidden">The 403's sentence, in the words of what the caller tried to do.</param>
    /// <param name="status">The status of a written value: 200, or 201 for a create.</param>
    public static IResult Answer<T>(CrmOutcome<T> outcome, string forbidden, int status = StatusCodes.Status200OK) => outcome switch
    {
        CrmOutcome<T>.Written written => Results.Json(written.Value, statusCode: status),
        CrmOutcome<T>.Removed => Results.NoContent(),
        CrmOutcome<T>.Forbidden => ProblemResults.Forbidden(forbidden),
        CrmOutcome<T>.Missing => Results.NotFound(),
        CrmOutcome<T>.Invalid invalid => ProblemResults.BadRequest(
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [invalid.Field] = [invalid.Message] }),
        CrmOutcome<T>.Conflict conflict => ProblemResults.Conflict(conflict.Title, conflict.Detail),
        CrmOutcome<T>.Stale stale => ProblemResults.Stale(stale.Noun),
        _ => throw new InvalidOperationException($"Unmapped crm outcome {outcome.GetType().Name}."),
    };
}
