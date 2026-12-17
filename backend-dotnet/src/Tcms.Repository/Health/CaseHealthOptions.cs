using Microsoft.Extensions.Options;

namespace Tcms.Repository.Health;

/// <summary>
/// The case-health recompute's switch and thresholds — the Java <c>CaseHealthProperties</c> (<c>tcms.case-health</c>), bound from
/// <see cref="SectionName"/> and refused on start by <see cref="CaseHealthOptionsValidator"/>. Instance-wide, as the Java's are: a per-project
/// setting would override these one day, not replace them.
/// </summary>
public sealed class CaseHealthOptions
{
    public const string SectionName = "Tcms:CaseHealth";

    /// <summary>The key <see cref="CaseHealthJob"/> and both event handlers are registered under: off, none of the three exists.</summary>
    public const string EnabledKey = SectionName + ":Enabled";

    /// <summary>Whether the hourly job and the two outbox handlers exist. On by default, as the Java's <c>matchIfMissing</c>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How stale a case's newest recorded result may be before <c>LONG_UNEXECUTED</c> is raised: 90 days.</summary>
    public TimeSpan LongUnexecuted { get; set; } = TimeSpan.FromDays(90);

    /// <summary>How long CI may go without posting a result for an <c>AUTOMATED</c> case before <c>STALE_AUTOMATION</c> is raised, and the other side of the same cutoff for <c>UNDECLARED_AUTOMATION</c>: 14 days.</summary>
    public TimeSpan StaleAutomation { get; set; } = TimeSpan.FromDays(14);
}

/// <summary>A zero or negative window would make every case long-unexecuted (or none), so the host refuses to start with one.</summary>
internal sealed class CaseHealthOptionsValidator : IValidateOptions<CaseHealthOptions>
{
    public ValidateOptionsResult Validate(string? name, CaseHealthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (options.LongUnexecuted <= TimeSpan.Zero)
        {
            failures.Add($"{CaseHealthOptions.SectionName}:LongUnexecuted must be a positive duration, was {options.LongUnexecuted}.");
        }

        if (options.StaleAutomation <= TimeSpan.Zero)
        {
            failures.Add($"{CaseHealthOptions.SectionName}:StaleAutomation must be a positive duration, was {options.StaleAutomation}.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
