using System.Text.Json.Nodes;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Tracker.Issues;

/// <summary>Plan 040's rules for which values are confirmed and which are only suggested. Pure.</summary>
internal static class SortingMarks
{
    /// <summary>
    /// A write is confirmed only when a signed-in person makes it: a user and no token. Automation has no user, and nothing a
    /// caller sends changes the answer.
    /// </summary>
    public static bool ByPerson(Guid? userId, ApiTokenPrincipal? token) => userId is not null && token is null;

    /// <summary>The fields that hold a live value nobody has confirmed, in the contract's order.</summary>
    public static IReadOnlyList<SortingField> Suggested(SortingState state, SortingVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(vocabulary);
        var suggested = new List<SortingField>();
        if (state.AreaId is { } area && vocabulary.Areas.ContainsKey(area) && !state.AreaConfirmed)
        {
            suggested.Add(SortingField.AREA);
        }

        if (state.AudienceId is { } audience && vocabulary.Audiences.ContainsKey(audience) && !state.AudienceConfirmed)
        {
            suggested.Add(SortingField.AUDIENCE);
        }

        if (state.StackId is not null && !state.StackConfirmed)
        {
            suggested.Add(SortingField.STACK);
        }

        if (state.Summary is not null && !state.SummaryConfirmed)
        {
            suggested.Add(SortingField.SUMMARY);
        }

        return suggested;
    }

    /// <summary>
    /// Adds to a history row each of the area, audience and summary whose value or mark the write changed. The stack has its
    /// own history rows for a change of value, so only a change of its mark alone is named here.
    /// </summary>
    public static void Record(JsonObject changes, SortingState before, SortingState after, SortingVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(vocabulary);
        if (before.AreaId != after.AreaId || before.AreaConfirmed != after.AreaConfirmed)
        {
            changes["area"] = NameOf(vocabulary.Areas, after.AreaId);
        }

        if (before.AudienceId != after.AudienceId || before.AudienceConfirmed != after.AudienceConfirmed)
        {
            changes["audience"] = NameOf(vocabulary.Audiences, after.AudienceId);
        }

        if (before.Summary != after.Summary || before.SummaryConfirmed != after.SummaryConfirmed)
        {
            changes["summary"] = after.Summary;
        }

        if (before.StackId == after.StackId && before.StackConfirmed != after.StackConfirmed)
        {
            changes["stackConfirmed"] = after.StackConfirmed;
        }
    }

    private static string? NameOf(IReadOnlyDictionary<Guid, string> names, Guid? id) =>
        id is { } value ? names.GetValueOrDefault(value) : null;
}
