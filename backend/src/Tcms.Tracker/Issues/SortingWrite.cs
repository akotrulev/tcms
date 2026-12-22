using Tcms.Http;

namespace Tcms.Tracker.Issues;

/// <summary>
/// What a create or a PATCH writes of the area, audience and summary (plan 040). A field not sent is untouched; a field sent as
/// null clears it. A create has no way to tell the two apart, so there a null or blank is not sent.
/// </summary>
internal sealed record SortingWrite(
    bool AreaSent, Guid? AreaId, bool AudienceSent, Guid? AudienceId, bool SummarySent, string? Summary)
{
    private const int MaxSummary = 200;

    /// <summary>True when an area or audience id has to be checked against the project's lists.</summary>
    public bool NamesAValue => AreaId is not null || AudienceId is not null;

    public static SortingWrite OfCreate(IssueBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var summary = Line(body.Summary);
        return new SortingWrite(
            body.AreaId is not null, body.AreaId, body.AudienceId is not null, body.AudienceId, summary is not null, summary);
    }

    public static SortingWrite OfPatch(IssueUpdateBody request, PatchBody patch)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(patch);
        return new SortingWrite(
            patch.Has("areaId"), request.AreaId,
            patch.Has("audienceId"), request.AudienceId,
            patch.Has("summary"), Line(request.Summary));
    }

    /// <summary>The field errors, or null when the ids are live values of their own lists and the summary is one short line.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors(SortingVocabulary vocabulary)
    {
        ArgumentNullException.ThrowIfNull(vocabulary);
        var errors = new FieldErrors();
        if (AreaId is { } area && !vocabulary.Areas.ContainsKey(area))
        {
            errors.Add("areaId", "Choose one of this project's areas.");
        }

        if (AudienceId is { } audience && !vocabulary.Audiences.ContainsKey(audience))
        {
            errors.Add("audienceId", "Choose one of this project's audiences.");
        }

        if (Summary?.Length > MaxSummary)
        {
            errors.Add("summary", $"A summary is at most {MaxSummary} characters; this one is {Summary.Length}.");
        }
        else if (Summary is not null && Summary.ReplaceLineEndings(string.Empty) != Summary)
        {
            errors.Add("summary", "A summary is one line.");
        }

        return errors.IsEmpty ? null : errors.ToDictionary();
    }

    private static string? Line(string? summary) => string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
}
