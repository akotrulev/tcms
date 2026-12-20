using System.Globalization;
using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary>Refuses the <see cref="StorageOptions"/> that are silently wrong, at start; each failure names its key.</summary>
/// <remarks>Whether a root is writable is <see cref="BlobRoot"/>'s check, made when its store is built (plan 025 D37).</remarks>
public sealed class StorageOptionsValidator : IValidateOptions<StorageOptions>
{
    public ValidateOptionsResult Validate(string? name, StorageOptions options)
    {
        var failures = Failures(options);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Every reason <paramref name="options"/> may not start; empty when they may.</summary>
    public static IReadOnlyList<string> Failures(StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        const string Key = StorageOptions.SectionName;
        AddIfBlank(failures, $"{Key}:Evidence:Root", options.Evidence.Root);
        AddIfBlank(failures, $"{Key}:Reports:Root", options.Reports.Root);
        AddIfBlank(failures, $"{Key}:RawReports:Root", options.RawReports.Root);
        if (options.MaxFileBytes < 1)
        {
            failures.Add(Text($"{Key}:MaxFileBytes must be at least 1, was {options.MaxFileBytes}."));
        }

        if (options.MaxRequestBytes <= options.MaxFileBytes)
        {
            failures.Add(Text(
                $"{Key}:MaxRequestBytes ({options.MaxRequestBytes}) must be larger than {Key}:MaxFileBytes ({options.MaxFileBytes}): the multipart envelope carries the other parts too, so an equal limit refuses a full-size file for a reason that names the file."));
        }

        AddIfNotAPercentage(failures, $"{Key}:MinFreePercent", options.MinFreePercent);
        AddIfNotAPercentage(failures, $"{Key}:WarnFreePercent", options.WarnFreePercent);
        return failures;
    }

    private static void AddIfNotAPercentage(List<string> failures, string key, int percent)
    {
        if (percent is < 0 or > 100)
        {
            failures.Add(Text($"{key} must be a percentage from 0 to 100, was {percent}."));
        }
    }

    private static void AddIfBlank(List<string> failures, string key, string? root)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            failures.Add($"{key} must name a directory.");
        }
    }

    private static string Text(FormattableString message) => message.ToString(CultureInfo.InvariantCulture);
}
