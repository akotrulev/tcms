using Microsoft.Extensions.Options;

namespace Tcms.Tracker.Imports;

/// <summary>Reports every bad <c>Tcms:Tracker:Imports</c> key at once, at start.</summary>
internal sealed class ImportSettingsValidator : IValidateOptions<ImportSettings>
{
    private static readonly TimeSpan LongestReadTimeout = TimeSpan.FromHours(1);

    public ValidateOptionsResult Validate(string? name, ImportSettings options)
    {
        var failures = new List<string>();
        if (options.MaxIssues < 1)
        {
            failures.Add($"{ImportSettings.SectionName}:{nameof(options.MaxIssues)} must be at least 1.");
        }

        if (options.ReadTimeout <= TimeSpan.Zero || options.ReadTimeout > LongestReadTimeout)
        {
            failures.Add($"{ImportSettings.SectionName}:{nameof(options.ReadTimeout)} must be above zero and at most one hour.");
        }

        if (options.RunTimeout <= TimeSpan.Zero)
        {
            failures.Add($"{ImportSettings.SectionName}:{nameof(options.RunTimeout)} must be above zero.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
