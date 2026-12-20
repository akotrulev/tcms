namespace Tcms.Tracker.Releases;

/// <summary>
/// What the Java <c>ReleaseService</c> refuses of a submitted release, and how it reads one. No format rule: <c>nightly</c> and
/// <c>2026-W31</c> are release names, and a target date in the past is a release that slipped.
/// </summary>
internal static class ReleaseRules
{
    public const int MaxVersion = 40;

    /// <summary>The version as stored: trimmed, and empty for none sent.</summary>
    public static string VersionOf(string? submitted) => submitted?.Trim() ?? string.Empty;

    /// <summary>A source system's version as this product stores it: cut to <see cref="MaxVersion"/> rather than refused.</summary>
    public static string ImportedVersion(string name)
    {
        var version = VersionOf(name);
        return version.Length > MaxVersion ? version[..MaxVersion] : version;
    }

    /// <summary>The field error of a version that cannot be stored, or null.</summary>
    public static ReleaseOutcome.Invalid? Refusal(string version)
    {
        if (version.Length == 0)
        {
            return Invalid("A release needs a version — the string you ship, like 2.4.");
        }

        return version.Length > MaxVersion ? Invalid($"A version is at most {MaxVersion} characters.") : null;
    }

    /// <summary>Whether another of the project's releases has this version, without regard to case (<c>uq_release_version</c>).</summary>
    public static bool Taken(IEnumerable<(Guid Id, string Version)> releases, string version, Guid? excluding) =>
        releases.Any(release => release.Id != excluding && string.Equals(release.Version, version, StringComparison.OrdinalIgnoreCase));

    /// <summary>Why a cut or closed release's version and target date no longer change.</summary>
    public static string FrozenDetail(string version, string status) =>
        $"Release {version} is {status.ToLowerInvariant()}. Its version and target date are what testers and CI were told, so they no "
        + "longer change; its description still can.";

    public static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The day the caller wrote, whatever offset the parser gave it.</summary>
    public static DateOnly? DayOf(DateTimeOffset? sent) => sent is { } value ? DateOnly.FromDateTime(value.DateTime) : null;

    private static ReleaseOutcome.Invalid Invalid(string message) => new(FieldErrors.One("version", message));
}
