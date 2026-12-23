using System.Diagnostics.CodeAnalysis;

namespace Tcms.Work.Home;

/// <summary>A digest as it may be stored: the trimmed text and the period it is about, in UTC.</summary>
internal sealed record DigestText(string Body, DateTimeOffset PeriodFrom, DateTimeOffset PeriodTo);

/// <summary>What a digest may say (spec 049 <c>## The digest, and who pays for it</c>). Pure.</summary>
internal static class DigestRules
{
    /// <summary>The most characters of a digest's text, after trimming.</summary>
    public const int MaxBody = 2000;

    /// <summary>The digest to store; or what is wrong with it, by member.</summary>
    /// <param name="now">The period cannot end after it.</param>
    public static bool TryRead(
        DigestBody? sent,
        DateTimeOffset now,
        [NotNullWhen(true)] out DigestText? digest,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var body = sent?.Body?.Trim() ?? string.Empty;
        var from = sent?.PeriodFrom?.ToUniversalTime();
        var to = sent?.PeriodTo?.ToUniversalTime();
        if (body.Length == 0)
        {
            errors["body"] = ["Write the digest first."];
        }
        else if (body.Length > MaxBody)
        {
            errors["body"] = [$"Keep it to {MaxBody} characters or fewer."];
        }
        else if (body.Contains('\0', StringComparison.Ordinal))
        {
            errors["body"] = ["It holds a character that cannot be stored."];
        }

        if (from is null)
        {
            errors["periodFrom"] = ["Say when the period starts."];
        }
        else if (from >= to)
        {
            errors["periodFrom"] = ["The period must start before it ends."];
        }

        if (to is null)
        {
            errors["periodTo"] = ["Say when the period ends."];
        }
        else if (to > now)
        {
            errors["periodTo"] = ["The period cannot end after now."];
        }

        if (errors.Count > 0 || from is not { } start || to is not { } end)
        {
            digest = null;
            refused = errors;
            return false;
        }

        digest = new DigestText(body, start, end);
        refused = null;
        return true;
    }
}
