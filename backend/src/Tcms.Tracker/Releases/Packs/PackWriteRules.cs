using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>When writing is asked for, of which parts and which entries (plan 044 §2). Pure.</summary>
internal static class PackWriteRules
{
    /// <summary>The request as it will be applied; or the members at fault.</summary>
    public static bool TryRead(
        PackWriteBody? body,
        [NotNullWhen(true)] out PackWriteAsk? ask,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body is null)
        {
            errors.Add("body", "Send an object, empty to ask for every part.");
        }

        if (body?.Part is < 1)
        {
            errors.Add("part", "Send a part number of 1 or more.");
        }

        if (body is { AreaId: not null, Part: null })
        {
            errors.Add("areaId", "Name the part of the area too.");
        }

        if (body is { Redraft: true, Part: null })
        {
            errors.Add("redraft", "Name the part to redraft.");
        }

        var keys = body?.Keys ?? [];
        if (keys.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("keys", "Send issue keys only.");
        }

        ask = errors.IsEmpty
            ? new PackWriteAsk(
                body!.Part is { } part ? new PackWritePart(body.AreaId, part) : null,
                keys.OfType<string>().Select(key => key.Trim()).ToHashSet(StringComparer.Ordinal),
                body.Redraft == true)
            : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>
    /// Whether the request marks the issue's entry for redraft: one it names, held or not; and with <c>redraft</c> every entry of
    /// the named part that nobody holds.
    /// </summary>
    public static bool Marks(PackWriteAsk ask, ReleaseIssue issue, bool held)
    {
        ArgumentNullException.ThrowIfNull(ask);
        ArgumentNullException.ThrowIfNull(issue);
        return ask.Keys.Contains(issue.Key)
            || (ask.Redraft && !held && ask.Part == new PackWritePart(issue.AreaId, issue.Part));
    }

    /// <summary>
    /// The parts with an entry missing or marked, in the release page's order: all of them, or <paramref name="only"/> when it
    /// is one of them.
    /// </summary>
    public static IReadOnlyList<PackWritePart> PartsToWrite(
        ReleaseContents contents, IReadOnlySet<string> keysToWrite, PackWritePart? only)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(keysToWrite);
        var waiting = contents.Issues
            .Where(issue => keysToWrite.Contains(issue.Key))
            .Select(issue => new PackWritePart(issue.AreaId, issue.Part))
            .ToHashSet();
        return contents.ReleaseAreas
            .Select(area => new PackWritePart(area.AreaId, area.Part))
            .Where(part => waiting.Contains(part) && (only is null || part == only))
            .ToList();
    }

    /// <summary>
    /// Whether another run is asked for after one ended: it wrote an entry and some of its part are still missing or marked. A
    /// run that wrote nothing asks for none, or an entry it cannot write would be asked for for ever.
    /// </summary>
    /// <param name="part">The entry of each issue of the part, null where there is none.</param>
    /// <param name="startedAt">When the run began. A person's save since then is theirs and not the run's.</param>
    public static bool AsksAgain(IReadOnlyCollection<ReleasePackEntryRow?> part, DateTime startedAt)
    {
        ArgumentNullException.ThrowIfNull(part);
        var wrote = part.Any(entry => entry is { EditedById: null } && entry.WrittenAt >= startedAt);
        return wrote && part.Any(entry => PackRules.ShouldWrite(entry is not null, entry?.RedraftRequestedAt is not null));
    }
}
