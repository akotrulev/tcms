using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>What the cut's rules said of a request: a refusal, or the next version and what stays behind.</summary>
internal abstract record CutDecision
{
    private CutDecision()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CutDecision;

    public sealed record NotOpen : CutDecision;

    /// <summary>The release's issues are no longer the ones the page showed.</summary>
    public sealed record Changed : CutDecision;

    public sealed record Empty : CutDecision;

    public sealed record VersionTaken(string Version) : CutDecision;

    public sealed record Proceed(string NextVersion, IReadOnlySet<string> Held) : CutDecision;

    /// <summary>Needs the cut would go without that the caller has not acknowledged.</summary>
    public sealed record NeedsUnmet(IReadOnlyList<NeedPair> Pairs) : CutDecision;
}

/// <summary>One release of a cut, with what the request says of it.</summary>
/// <param name="Field">What its field errors are filed under: nothing for the release on the path, <c>also[n].</c> for another.</param>
internal sealed record CutChoice(Guid ReleaseId, string Field, CutBody? Body);

/// <summary>What happens to one issue of the release that is cut.</summary>
internal enum CutMove
{
    /// <summary>It is in the cut release and stays there.</summary>
    Stays,

    /// <summary>In the release, and held back: it goes to the next one, still in it.</summary>
    HeldBack,

    /// <summary>It only targets the release, so it goes to the next one, still targeting.</summary>
    MovesOn,
}

/// <summary>The rules of a cut (plan 041 §2, plan 042 §2), in the order they refuse, and of the part an issue reads as. Pure.</summary>
internal static class CutRules
{
    /// <summary>The releases one request cuts: the one on the path, then those of <c>also</c> in the order it names them.</summary>
    /// <returns>No choices and the refusal when an entry names no release, or one is named twice.</returns>
    public static (IReadOnlyList<CutChoice> Choices, CutDecision.Invalid? Invalid) ChoicesOf(Guid releaseId, CutBody? body)
    {
        var choices = new List<CutChoice> { new(releaseId, string.Empty, body) };
        var named = new HashSet<Guid> { releaseId };
        foreach (var (further, index) in (body?.Also ?? []).Select((further, index) => (further, index)))
        {
            var field = $"also[{index}]";
            if (further?.ReleaseId is not { } id)
            {
                return ([], Refused($"{field}.releaseId", "Name the release to cut."));
            }

            if (!named.Add(id))
            {
                return ([], Refused($"{field}.releaseId", "Name each release once."));
            }

            var own = new CutBody(further.SeenKeys, further.HoldBack, further.NextVersion, further.NextTargetDate);
            choices.Add(new CutChoice(id, $"{field}.", own));
        }

        return (choices, null);
    }

    /// <summary>A release's refusal with its field errors filed under <paramref name="field"/>, the request's path to it.</summary>
    public static CutDecision Under(string field, CutDecision decision) =>
        decision is CutDecision.Invalid invalid
            ? new CutDecision.Invalid(invalid.Errors.ToDictionary(error => field + error.Key, error => error.Value))
            : decision;

    /// <summary>The unmet needs the caller has not said to cut without. An acknowledged pair that is not unmet is ignored.</summary>
    public static IReadOnlyList<NeedPair> Unacknowledged(
        IReadOnlyList<NeedPair> unmet, IReadOnlyList<NeedPair?>? acknowledged)
    {
        ArgumentNullException.ThrowIfNull(unmet);
        return unmet.Except((acknowledged ?? []).OfType<NeedPair>()).ToList();
    }

    /// <param name="version">The version of the release being cut.</param>
    /// <param name="counted">The keys of the issues that would go to testing now.</param>
    /// <param name="taken">Every version the stack holds.</param>
    public static CutDecision Decide(
        ReleaseStatus status,
        string version,
        IReadOnlyCollection<string> counted,
        IReadOnlyCollection<string> taken,
        CutBody? body)
    {
        ArgumentNullException.ThrowIfNull(counted);
        ArgumentNullException.ThrowIfNull(taken);
        if (body is not { SeenKeys: { } seen, HoldBack: { } holdBack })
        {
            return Refused(
                body?.SeenKeys is null ? "seenKeys" : "holdBack",
                body?.SeenKeys is null ? "Send the keys of the issues the page showed." : "Send the keys to hold back, or an empty list.");
        }

        if (status != ReleaseStatus.OPEN)
        {
            return new CutDecision.NotOpen();
        }

        var shown = seen.ToHashSet(StringComparer.Ordinal);
        if (!shown.SetEquals(counted))
        {
            return new CutDecision.Changed();
        }

        if (!holdBack.All(shown.Contains))
        {
            return Refused("holdBack", "Hold back only issues the page showed.");
        }

        var held = holdBack.ToHashSet(StringComparer.Ordinal);
        if (counted.All(held.Contains))
        {
            return new CutDecision.Empty();
        }

        var next = body.NextVersion is null ? NextVersion.After(version, taken) : ReleaseRules.VersionOf(body.NextVersion);
        if (ReleaseRules.Refusal(next) is { } refused)
        {
            return Refused("nextVersion", refused.Errors["version"][0]);
        }

        return taken.Contains(next, StringComparer.OrdinalIgnoreCase)
            ? new CutDecision.VersionTaken(next)
            : new CutDecision.Proceed(next, held);
    }

    /// <summary>Where an issue of the release goes. A held-back story takes its tasks that are in the release with it.</summary>
    /// <param name="included">Whether its work is in the release, rather than only targeting it.</param>
    /// <param name="held">The ids of the held-back issues.</param>
    public static CutMove MoveOf(Guid issueId, Guid? parentId, bool included, IReadOnlySet<Guid> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        if (!included)
        {
            return CutMove.MovesOn;
        }

        return held.Contains(issueId) || (parentId is { } parent && held.Contains(parent)) ? CutMove.HeldBack : CutMove.Stays;
    }

    /// <summary>
    /// The part an issue reads as: the one it was given while its area is still the one it was given under and that part exists,
    /// else its area's lowest part, else 1.
    /// </summary>
    /// <param name="areaParts">The parts the release has for the issue's current live area.</param>
    public static int PartOf(int? given, Guid? givenArea, Guid? area, IReadOnlyCollection<int> areaParts)
    {
        ArgumentNullException.ThrowIfNull(areaParts);
        if (given is { } part && givenArea == area && areaParts.Contains(part))
        {
            return part;
        }

        return areaParts.Count == 0 ? 1 : areaParts.Min();
    }

    private static CutDecision.Invalid Refused(string field, string message) => new(FieldErrors.One(field, message));
}
