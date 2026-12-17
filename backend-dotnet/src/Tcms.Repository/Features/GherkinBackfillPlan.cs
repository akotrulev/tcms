using Tcms.Http;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Features;

/// <summary>
/// The decisions of <see cref="GherkinBackfill"/> that need no row, so every branch of "migrate, or say why not" is tested without a database. The
/// service gathers the facts about one case and asks; this answers with the refusal, or with the edit to write.
/// </summary>
internal static class GherkinBackfillPlan
{
    public const string ChangeComment = "Migrated from gherkin_source by migrate-gherkin-source";

    /// <summary>The overlay is told the body mentioned <c>steps</c>, and nothing else: every other member is the stored case's.</summary>
    public static PatchBody MentionsSteps { get; } = new(System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string, object?> { ["steps"] = null }));

    /// <summary>What was decided about one case: a final entry, or an edit to write beside the entry to report once it is written.</summary>
    public sealed record Decision(GherkinBackfillReport.Entry? Final, CaseEdit? Edit, string? Note);

    /// <param name="live">The case is still live in its project: it can vanish between the selection and now.</param>
    /// <param name="hasSteps">It already has step rows, so there is nothing to migrate.</param>
    /// <param name="stored">The case as the overlay's stored side: the row spelled back with no steps. Null only when the case is not live.</param>
    /// <param name="validate">The edit rules over the overlaid request; the service supplies the facts they need.</param>
    public static Decision Decide(
        string caseKey, bool live, bool hasSteps, string? source, CaseRequest? stored, Func<CaseRequest, CaseEdit.Outcome> validate)
    {
        ArgumentNullException.ThrowIfNull(validate);

        // Reported rather than dropped: a case that vanishes mid-run is a fact about a concurrent editor, and a silent shrink in the totals is the
        // shape an operator cannot tell from a bug in the query.
        if (!live)
        {
            return Refused(GherkinBackfillReport.Entry.NotMigrated(caseKey, "the case is no longer live"));
        }

        if (hasSteps)
        {
            return Refused(GherkinBackfillReport.Entry.AlreadyMigrated(caseKey));
        }

        ArgumentNullException.ThrowIfNull(stored);
        GherkinParsed parsed;
        try
        {
            parsed = GherkinScenarios.Parse(source);
        }
        catch (GherkinSyntaxException refused)
        {
            // Passed through verbatim, so the operator's report and the paste dialog say the same thing about the same text (api-surface §5.1).
            return Refused(GherkinBackfillReport.Entry.NotMigrated(caseKey, refused.Message));
        }

        return validate(RequestOf(stored, parsed)) switch
        {
            CaseEdit.Outcome.Invalid invalid =>
                Refused(GherkinBackfillReport.Entry.NotMigrated(caseKey, "the migrated case does not validate: " + FirstError(invalid))),
            CaseEdit.Outcome.Valid valid => new Decision(null, valid.Edit, NoteFor(parsed)),
            _ => throw new InvalidOperationException("Unmapped case edit outcome."),
        };
    }

    /// <summary>
    /// The stored case with the parsed steps and the change comment laid over it. The four members the overlay takes from the body as sent are
    /// spelled back from the row (this is a migration, so "what the caller sent" is "what is already there"); every collection stays null, "leave it
    /// alone", so the stored classification, tags, conditions and declines are carried into the edit unchanged.
    /// </summary>
    public static CaseRequest RequestOf(CaseRequest stored, GherkinParsed parsed)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(parsed);
        var sent = new CaseRequest(
            stored.Title,
            null,
            null,
            null,
            null,
            stored.StepFormat,
            stored.Priority,
            null,
            stored.AutomationStatus,
            null,
            null,
            null,
            [.. parsed.Steps.Select(step => ImportPlanning.StepOf(step))],
            ChangeComment,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
        return CaseRequest.Overlay(stored, sent, MentionsSteps);
    }

    /// <summary>The Background has no home on a case (the preconditions are library entries a human attaches), so it is reported rather than lost.</summary>
    public static string? NoteFor(GherkinParsed parsed)
    {
        ArgumentNullException.ThrowIfNull(parsed);
        return parsed.Background.Count == 0
            ? null
            : $"background-skipped: {parsed.Background.Count} step(s) a human must attach as preconditions";
    }

    public static string FirstError(CaseEdit.Outcome.Invalid invalid)
    {
        ArgumentNullException.ThrowIfNull(invalid);
        var field = invalid.Errors.First();
        return $"{field.Key}: {field.Value[0]}";
    }

    private static Decision Refused(GherkinBackfillReport.Entry entry) => new(entry, null, null);
}
