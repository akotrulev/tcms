using System.Text;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>A post that may proceed — the Java <c>IngestionEdit</c>. The messages are the Java's.</summary>
internal sealed record IngestionEdit(ReportFormat Format, string Report, string IdempotencyKey, IngestionBody Body)
{
    /// <summary>In bytes of UTF-8, which is what the column and the heap see.</summary>
    public const int MaxReportBytes = 1024 * 1024;

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    internal abstract record Outcome
    {
        internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        internal sealed record Valid(IngestionEdit Edit) : Outcome;
    }

    /// <param name="idempotencyKey">Required here, unlike a run create: the one caller retries automatically.</param>
    public static Outcome Validate(IngestionBody? body, string? idempotencyKey)
    {
        var errors = new FieldErrors();
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            errors.Add("Idempotency-Key", "Send an Idempotency-Key header — it is what stops a CI retry posting the same report twice.");
        }
        else if (idempotencyKey.Length > MaxIdempotencyKey)
        {
            errors.Add("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters.");
        }

        if (body is null)
        {
            errors.Add("report", "Send a report.");
            return new Outcome.Invalid(errors.ToDictionary());
        }

        var format = FormatOf(body.Format);
        if (format is null)
        {
            errors.Add("format", "Name the report format — one of JUNIT, TESTNG, ALLURE or CUCUMBER.");
        }

        if (string.IsNullOrWhiteSpace(body.Report))
        {
            errors.Add("report", "Send the report file's contents.");
        }
        else if (Encoding.UTF8.GetByteCount(body.Report) > MaxReportBytes)
        {
            errors.Add("report", $"That report is larger than the {MaxReportBytes / 1024} KB limit. Post it in parts, one run per part.");
        }

        return errors.IsEmpty
            ? new Outcome.Valid(new IngestionEdit(format!.Value, body.Report!, idempotencyKey!, body))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    private static ReportFormat? FormatOf(string? sent) =>
        Enum.GetValues<ReportFormat>().Where(format => format.ToString() == sent).ToList() is [var known] ? known : null;
}
