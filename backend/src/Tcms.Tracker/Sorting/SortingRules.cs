using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Sorting;

/// <summary>
/// The spec's <em>What sorting may write</em>. Pure: what a model answers is untrusted, so only these rules decide what is
/// written. An issue in a cut or closed release or deleted is refused whole by the caller; <c>isFrozen</c> repeats the first
/// for the questions asked before an answer exists.
/// </summary>
internal static class SortingRules
{
    private static readonly SortingField[] Fields =
        [SortingField.AREA, SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY];

    /// <summary>Null when sorting may write the field, else why not.</summary>
    public static SortingSkipReason? Refusal(SortingField field, SortingState state, SortingVocabulary vocabulary, bool isEpic)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(vocabulary);
        return field switch
        {
            SortingField.AREA => Kept(state.AreaId, state.AreaConfirmed, vocabulary.Areas),
            SortingField.AUDIENCE => Kept(state.AudienceId, state.AudienceConfirmed, vocabulary.Audiences),
            SortingField.STACK when isEpic => SortingSkipReason.Epic,
            SortingField.STACK when state.StackId is not null => SortingSkipReason.AlreadySet,
            SortingField.STACK => state.StackConfirmed ? SortingSkipReason.Confirmed : null,
            _ => state.SummaryConfirmed ? SortingSkipReason.Confirmed : null,
        };
    }

    /// <summary>The fields an answer may set.</summary>
    public static IReadOnlyList<SortingField> Fillable(SortingState state, SortingVocabulary vocabulary, bool isEpic, bool isFrozen) =>
        isFrozen ? [] : [.. Fields.Where(field => Refusal(field, state, vocabulary, isEpic) is null)];

    /// <summary>True when a field sorting may write holds no live value: what "sort unsorted issues" queues.</summary>
    public static bool IsMissingAValue(SortingState state, SortingVocabulary vocabulary, bool isEpic, bool isFrozen) =>
        Fillable(state, vocabulary, isEpic, isFrozen).Any(field => IsEmpty(field, state, vocabulary));

    public static SortingDecision Decide(
        SortingAnswer answer,
        SortingState state,
        SortingVocabulary vocabulary,
        IReadOnlyDictionary<Guid, string> stacks,
        bool isEpic)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(stacks);
        var set = new List<SortingField>();
        var skipped = new List<SortingSkip>();
        string? proposed = null;

        Guid? Named(SortingField field, string? name, IReadOnlyDictionary<Guid, string> names)
        {
            if (Text(name) is not { } wanted)
            {
                return null;
            }

            if (Refusal(field, state, vocabulary, isEpic) is { } reason)
            {
                skipped.Add(new SortingSkip(field, reason));
                return null;
            }

            if (IdOf(names, wanted) is { } id)
            {
                set.Add(field);
                return id;
            }

            if (field == SortingField.AREA)
            {
                proposed = wanted;
            }
            else
            {
                skipped.Add(new SortingSkip(field, SortingSkipReason.UnknownValue));
            }

            return null;
        }

        var area = Named(SortingField.AREA, answer.Area, vocabulary.Areas);
        var audience = Named(SortingField.AUDIENCE, answer.Audience, vocabulary.Audiences);
        var stack = Named(SortingField.STACK, answer.Stack, stacks);
        var summary = Text(answer.Summary);
        if (summary is not null)
        {
            if (Refusal(SortingField.SUMMARY, state, vocabulary, isEpic) is { } reason)
            {
                skipped.Add(new SortingSkip(SortingField.SUMMARY, reason));
                summary = null;
            }
            else
            {
                set.Add(SortingField.SUMMARY);
            }
        }

        return new SortingDecision(area, audience, stack, summary, proposed, set, skipped);
    }

    /// <summary>The id a name stands for, without case; null when the list has no such name.</summary>
    public static Guid? IdOf(IReadOnlyDictionary<Guid, string> names, string name)
    {
        ArgumentNullException.ThrowIfNull(names);
        var matches = names.Where(entry => string.Equals(entry.Value, name, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count == 0 ? null : matches[0].Key;
    }

    private static string? Text(string? answered) => string.IsNullOrWhiteSpace(answered) ? null : answered.Trim();

    /// <summary>A person's mark keeps a live value, or an empty field they cleared. On a retired value it counts as none.</summary>
    private static SortingSkipReason? Kept(Guid? id, bool confirmed, IReadOnlyDictionary<Guid, string> live) =>
        confirmed && (id is not { } value || live.ContainsKey(value)) ? SortingSkipReason.Confirmed : null;

    private static bool IsEmpty(SortingField field, SortingState state, SortingVocabulary vocabulary) => field switch
    {
        SortingField.AREA => state.AreaId is not { } area || !vocabulary.Areas.ContainsKey(area),
        SortingField.AUDIENCE => state.AudienceId is not { } audience || !vocabulary.Audiences.ContainsKey(audience),
        SortingField.STACK => state.StackId is null,
        _ => state.Summary is null,
    };
}
