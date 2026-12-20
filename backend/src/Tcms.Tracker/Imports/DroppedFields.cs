using System.Collections.Frozen;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Which source fields are not imported, and why — the Java <c>DroppedFields</c>. The preview serves this list and the run
/// stores it, so the two cannot disagree.
/// </summary>
internal static class DroppedFields
{
    private const string Points = "estimates here are hours; points have no conversion";

    private const string Sprints = "releases replace sprints (D6); this run kept nothing in their place";

    /// <summary>The sprint row stays when each sprint was kept as a label: only its sentence says what survived.</summary>
    private const string SprintKept =
        "releases replace sprints (D6); each sprint was kept as a label, which carries no dates, capacity or board";

    /// <summary>A version still unreleased in the source makes no release here (plan 036 §2): the report is where its name survives.</summary>
    private const string UnreleasedVersion =
        "unreleased in the source; no release is made for it and its issues arrive with no stack and no release";

    private const string NoCustomFields = "no custom fields in this product";

    private const string NoEquivalent = "no equivalent in this product";

    /// <summary>The fields this product has a real answer about, by the source's display name in any case.</summary>
    private static readonly FrozenDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["story points"] = Points,
        ["story point estimate"] = Points,
        ["sprint"] = Sprints,
        ["iteration path"] = Sprints,
        ["epic colour"] = "no equivalent",
        ["epic color"] = "no equivalent",
        ["flagged"] = "use a label or the Blocked status",
        ["request type"] = "this is not a service desk",
        ["time tracking"] = "time entries here belong to a person and a period",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>Jira calls it <c>Sprint</c> and Azure DevOps <c>Iteration Path</c>; both are kept as labels by one option.</summary>
    private static readonly FrozenSet<string> SprintFields =
        new[] { "sprint", "iteration path" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <param name="labelPerSprint">Whether the run keeps one label per sprint; the preview passes false.</param>
    /// <returns>One row per field, in the source's own order, which the report renders as stored.</returns>
    public static IReadOnlyList<DroppedField> Of(SourceProjectSnapshot snapshot, bool labelPerSprint) =>
    [
        .. snapshot.Fields.Select(field => new DroppedField(
            fieldType: field.Type,
            name: field.Custom ? $"Custom: \"{field.Name}\"" : field.Name,
            reason: ReasonFor(field, labelPerSprint),
            valueCount: field.ValueCount)),
        .. snapshot.Versions.Where(version => !version.Released).Select(version => new DroppedField(
            fieldType: "version",
            name: version.Name,
            reason: UnreleasedVersion,
            valueCount: snapshot.Issues.Count(issue => issue.FixVersions.Contains(version.Name, StringComparer.Ordinal)))),
    ];

    private static string ReasonFor(SourceField field, bool labelPerSprint)
    {
        var name = field.Name.Trim();
        if (labelPerSprint && SprintFields.Contains(name))
        {
            return SprintKept;
        }

        return Reasons.TryGetValue(name, out var known) ? known : field.Custom ? NoCustomFields : NoEquivalent;
    }
}
