using Tcms.Http;

namespace Tcms.Staffing;

/// <summary>What an allocation says about its person on its project: the share, the days and the note.</summary>
internal sealed record AllocationTerms(int Percent, DateOnly StartsOn, DateOnly EndsOn, string? Note)
{
    private const int MinPercent = 1;
    private const int MaxPercent = 100;

    /// <summary>
    /// The first thing wrong with a share and a range, as its field and sentence, or the terms. One of the two is null.
    /// </summary>
    public static (AllocationTerms? Terms, (string Field, string Message)? Refusal) Validate(
        int percent, DateOnly? startsOn, DateOnly? endsOn, string? note)
    {
        if (percent is < MinPercent or > MaxPercent)
        {
            return Refused(
                "percent",
                $"An allocation runs from {MinPercent} to {MaxPercent}% of one person's own capacity. Booking somebody across two "
                + "projects is two allocations, and the total is what over-allocation reports.");
        }

        if (startsOn is not { } first || endsOn is not { } last)
        {
            return Refused("startsOn", "An allocation needs a first and a last day.");
        }

        return last < first
            ? Refused("endsOn", "The last day cannot be before the first.")
            : (new AllocationTerms(percent, first, last, note), null);
    }

    /// <summary>
    /// These terms with a <c>PATCH</c> laid over them, unjudged. An absent member keeps its value; only <c>note</c> can be cleared
    /// by sending null, since the other three have no empty value.
    /// </summary>
    public AllocationTerms Patched(AllocationPatchBody patch, PatchBody sent) => new(
        patch.Percent is { } percent && sent.Has("percent") ? percent : Percent,
        patch.StartsOn is { } startsOn && sent.Has("startsOn") ? startsOn : StartsOn,
        patch.EndsOn is { } endsOn && sent.Has("endsOn") ? endsOn : EndsOn,
        sent.Has("note") ? patch.Note : Note);

    private static (AllocationTerms?, (string, string)?) Refused(string field, string message) => (null, (field, message));
}
