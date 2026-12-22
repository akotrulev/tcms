using Tcms.Http.Contract;

namespace Tcms.Assist;

/// <summary>A validated result report.</summary>
internal sealed record AiRunReport(
    AiJobResultOutcome Outcome, string? ErrorCode, string? Summary, string Model, long InputTokens, long OutputTokens)
{
    private const int MaxErrorCode = 100;
    private const int MaxSummary = 2000;

    /// <returns>The report, or every error of <paramref name="body"/> by field.</returns>
    public static (AiRunReport? Report, IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) Validate(AiJobResultBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        AiJobResultOutcome? outcome = body.Outcome switch
        {
            "DONE" => AiJobResultOutcome.DONE,
            "FAILED" => AiJobResultOutcome.FAILED,
            "RETRY" => AiJobResultOutcome.RETRY,
            "KEY_REFUSED" => AiJobResultOutcome.KEY_REFUSED,
            _ => null,
        };
        if (outcome is null)
        {
            errors["outcome"] = ["Choose DONE, FAILED, RETRY or KEY_REFUSED."];
        }

        if (string.IsNullOrWhiteSpace(body.Model))
        {
            errors["model"] = ["Name the model that ran."];
        }

        Require(errors, "inputTokens", body.InputTokens);
        Require(errors, "outputTokens", body.OutputTokens);
        Bound(errors, "errorCode", body.ErrorCode, MaxErrorCode);
        Bound(errors, "summary", body.Summary, MaxSummary);
        return errors.Count > 0
            ? (null, errors)
            : (new AiRunReport(
                outcome!.Value, body.ErrorCode, body.Summary, body.Model!, body.InputTokens!.Value, body.OutputTokens!.Value), errors);
    }

    private static void Require(Dictionary<string, IReadOnlyList<string>> errors, string field, long? tokens)
    {
        if (tokens is not >= 0)
        {
            errors[field] = ["Give a count of zero or more."];
        }
    }

    private static void Bound(Dictionary<string, IReadOnlyList<string>> errors, string field, string? value, int max)
    {
        if (value?.Length > max)
        {
            errors[field] = [$"Use at most {max} characters."];
        }
    }
}
