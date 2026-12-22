using System.Text.Json;

namespace Tcms.Project;

/// <summary>
/// The validated settings of a <c>PUT /projects/{projectId}/settings</c> — the Java <c>ProjectSettingsService.apply</c>'s
/// checks. The PUT is a whole document: an absent flag is off, an absent <c>trackTime</c> is on (its default), and the peer
/// count and the mode are required. <c>releaseAreaLimit</c> is the exception (plan 041): absent keeps the stored one.
/// </summary>
internal sealed record SettingsEdit(ReviewSettings Settings, bool TrackTime, AreaLimitEdit Limit)
{
    public const int MaxPeerReviews = 20;
    public const int MaxAreaLimit = 100;

    public static Outcome Validate(ProjectSettingsBody? body)
    {
        if (body is null)
        {
            return Refuse("settings", "Send the project's settings.");
        }

        var errors = new FieldErrors();
        var mode = ParseMode(body.EditAfterApproval);
        if (mode is null)
        {
            errors.Add("editAfterApproval", "Choose what an edit to an approved artifact does: RETAIN or RE_REVIEW.");
        }

        var peers = body.RequiredPeerReviews;
        if (peers is null)
        {
            errors.Add("requiredPeerReviews", "Give a number of required peer reviews.");
        }
        else if (peers is < 0 or > MaxPeerReviews)
        {
            errors.Add("requiredPeerReviews", $"Required peer reviews must be between 0 and {MaxPeerReviews}.");
        }

        var limit = ParseLimit(body.ReleaseAreaLimit);
        if (limit is null)
        {
            errors.Add("releaseAreaLimit", $"Split an area at 1 to {MaxAreaLimit} issues, or send null to never split.");
        }

        if (!errors.IsEmpty || mode is null || peers is not { } required || limit is null)
        {
            return new Outcome.Invalid(errors.ToDictionary());
        }

        var settings = new ReviewSettings(
            body.ReviewEnabledCase == true,
            body.ReviewEnabledSuite == true,
            body.ReviewEnabledPlan == true,
            body.ReviewEnabledDoc == true,
            required,
            body.AuthorMayApproveOwnWork == true,
            mode,
            body.RequireApprovedCaseForRun == true,
            body.ReviewEnabledIssue == true);
        return new Outcome.Valid(new SettingsEdit(settings, body.TrackTime != false, limit));
    }

    /// <summary>Absent, <c>null</c> or a whole number in range; null for anything else.</summary>
    private static AreaLimitEdit? ParseLimit(JsonElement sent) => sent.ValueKind switch
    {
        JsonValueKind.Undefined => new AreaLimitEdit(false, null),
        JsonValueKind.Null => new AreaLimitEdit(true, null),
        JsonValueKind.Number when sent.TryGetInt32(out var number) && number is >= 1 and <= MaxAreaLimit =>
            new AreaLimitEdit(true, (short)number),
        _ => null,
    };

    /// <summary>The mode without case or surrounding space, as the Java read it; anything else is null.</summary>
    internal static string? ParseMode(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        EditAfterApprovalMode.Retain => EditAfterApprovalMode.Retain,
        EditAfterApprovalMode.ReReview => EditAfterApprovalMode.ReReview,
        _ => null,
    };

    private static Outcome.Invalid Refuse(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });

    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Valid(SettingsEdit Edit) : Outcome;

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;
    }
}

/// <summary>What an update said about the area limit: nothing, or the value to store, null for never split.</summary>
internal sealed record AreaLimitEdit(bool Sent, short? Value);
