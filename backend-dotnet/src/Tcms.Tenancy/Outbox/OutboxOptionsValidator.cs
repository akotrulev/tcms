using System.Globalization;
using Microsoft.Extensions.Options;

namespace Tcms.Tenancy;

/// <summary>
/// Refuses the <see cref="OutboxOptions"/> that are silently wrong, at start — the Java <c>OutboxProperties</c>
/// compact constructor. Each failure names the option by its configuration key.
/// </summary>
public sealed class OutboxOptionsValidator : IValidateOptions<OutboxOptions>
{
    public ValidateOptionsResult Validate(string? name, OutboxOptions options)
    {
        var failures = Failures(options);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Every reason <paramref name="options"/> may not start; empty when they may.</summary>
    /// <remarks>
    /// A lease shorter than the interval is the combination that double-delivers: a row whose attempt outlasts one
    /// tick is due again while it runs, the next tick claims it, and both handlers run.
    /// </remarks>
    public static IReadOnlyList<string> Failures(OutboxOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        const string Key = OutboxOptions.SectionName;
        if (options.Interval <= TimeSpan.Zero)
        {
            failures.Add(Text($"{Key}:Interval must be a positive duration, was {options.Interval}."));
        }

        if (options.BatchSize < 1)
        {
            failures.Add(Text($"{Key}:BatchSize must be at least 1, was {options.BatchSize}."));
        }

        if (options.MaxAttempts < 1)
        {
            failures.Add(Text($"{Key}:MaxAttempts must be at least 1, was {options.MaxAttempts}."));
        }

        if (options.Lease < options.Interval)
        {
            failures.Add(Text(
                $"{Key}:Lease ({options.Lease}) must be at least {Key}:Interval ({options.Interval}), or every delivery slower than one tick is delivered twice."));
        }

        if (options.Backoff.Any(wait => wait < TimeSpan.Zero))
        {
            failures.Add(Text($"{Key}:Backoff must not contain a negative duration, was [{string.Join(", ", options.Backoff)}]."));
        }

        return failures;
    }

    private static string Text(FormattableString message) => message.ToString(CultureInfo.InvariantCulture);
}
