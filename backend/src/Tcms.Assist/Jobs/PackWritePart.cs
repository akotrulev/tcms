using System.Globalization;

namespace Tcms.Assist.Jobs;

/// <summary>
/// One part of a release area as a writing job is queued for it; a null area is "No area". This module's reading of the
/// events' member, whose names are a wire format.
/// </summary>
internal sealed record PackWritePart(Guid? AreaId, int Part)
{
    private const string NoArea = "none";

    /// <summary>The area as the job and its tools name it: its id, or <c>none</c>.</summary>
    public string Area => AreaId?.ToString("D") ?? NoArea;

    /// <summary>The job's <c>subject_key</c>.</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Area}:{Part}");

    /// <summary>The part a <see cref="Key"/> names.</summary>
    public static PackWritePart FromKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var separator = key.LastIndexOf(':');
        var area = key[..separator];
        return new PackWritePart(
            area == NoArea ? null : Guid.ParseExact(area, "D"),
            int.Parse(key[(separator + 1)..], CultureInfo.InvariantCulture));
    }
}
