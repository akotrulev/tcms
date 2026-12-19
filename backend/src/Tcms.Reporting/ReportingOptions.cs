using Microsoft.Extensions.Options;

namespace Tcms.Reporting;

/// <summary>
/// Reporting's switch and thresholds — the Java <c>ReportingProperties</c> (<c>tcms.reporting</c>), bound from
/// <see cref="SectionName"/> and refused on start by <see cref="ReportingOptionsValidator"/>. Instance-wide.
/// </summary>
public sealed class ReportingOptions
{
    public const string SectionName = "Tcms:Reporting";

    /// <summary>The key the two scheduled jobs and the results handler are registered under: off, none of them exists.</summary>
    public const string EnabledKey = SectionName + ":Enabled";

    /// <summary>Whether the fact log refreshes and the report jobs run by themselves. On by default, as the Java's <c>matchIfMissing</c>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How many of a case's newest recorded results must all be failures before <c>FAILING_REPEATEDLY</c> is raised.</summary>
    public int FailingRepeatedlyWindow { get; set; } = 3;

    /// <summary>How far back flake scoring reads.</summary>
    public TimeSpan FlakeWindow { get; set; } = TimeSpan.FromDays(90);

    /// <summary>The pairs of outcomes inside one cell needed before a flake score is claimed at all.</summary>
    public int FlakeMinimumTransitions { get; set; } = 4;

    /// <summary>How long a report job may sit <c>RUNNING</c> before it is failed.</summary>
    public TimeSpan StuckJobTimeout { get; set; } = TimeSpan.FromMinutes(15);
}

/// <summary>Each bound is the value at which a setting stops meaning what it says, so the host refuses to start below it.</summary>
internal sealed class ReportingOptionsValidator : IValidateOptions<ReportingOptions>
{
    public ValidateOptionsResult Validate(string? name, ReportingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (options.FailingRepeatedlyWindow < 2)
        {
            failures.Add(
                $"{ReportingOptions.SectionName}:FailingRepeatedlyWindow must be at least 2 — a window of 1 makes "
                + "FAILING_REPEATEDLY mean 'failed', which every other surface already says. Was "
                + $"{options.FailingRepeatedlyWindow}");
        }

        if (options.FlakeWindow <= TimeSpan.Zero)
        {
            failures.Add(
                $"{ReportingOptions.SectionName}:FlakeWindow must be a positive duration — a non-positive window selects "
                + "no executions, so every case scores null and the board's quarantine worklist is empty for a reason "
                + $"nobody can see. Was {options.FlakeWindow}");
        }

        if (options.StuckJobTimeout <= TimeSpan.Zero)
        {
            failures.Add(
                $"{ReportingOptions.SectionName}:StuckJobTimeout must be a positive duration — a non-positive one fails "
                + "every job at the moment it is claimed, including the one the worker is running. Was "
                + $"{options.StuckJobTimeout}");
        }

        if (options.FlakeMinimumTransitions < 1)
        {
            failures.Add(
                $"{ReportingOptions.SectionName}:FlakeMinimumTransitions must be at least 1 — a floor of 0 gives every "
                + "case that ever ran twice a score, and the first case to go pass-then-fail reports a perfect 1.0. Was "
                + $"{options.FlakeMinimumTransitions}");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
