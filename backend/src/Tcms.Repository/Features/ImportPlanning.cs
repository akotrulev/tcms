using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Suites;

namespace Tcms.Repository.Features;

/// <summary>
/// The decisions of <c>FeatureImportService</c> that need no row, so they are tested without a database: the request bounds, the Background key
/// and title, which stored step an edited one keeps, the body an imported case is written from, and the totals.
/// </summary>
internal static partial class ImportPlanning
{
    /// <summary>The request-shape bounds, all four checked before anything else (api-surface §3).</summary>
    public const int MaxFiles = 200;
    public const int MaxPath = 1024;
    public const int MaxFileBytes = 1024 * 1024;
    public const int MaxTotalBytes = 8 * 1024 * 1024;

    /// <summary>The same cap <c>POST /cases/bulk</c> uses, applied to the unit this endpoint writes.</summary>
    public const int MaxScenarios = 500;

    /// <summary>The change comment every imported version carries, so history says where the edit came from.</summary>
    public const string ChangeComment = "Imported from a .feature file";

    /// <summary>The prefix on every <c>condition.imported_key</c>: visibly namespaced, so a human reading the column can tell what wrote it.</summary>
    private const string KeyPrefix = "bg:";

    /// <summary>
    /// Where a title is cut, and why it is cut rather than refused (OQ3): <see cref="ConditionEdit.MaxTitle"/> is 150 and a Gherkin step is
    /// occasionally longer. Refusing the file would make one long sentence the reason forty files did not import, for a limit that keeps a picker
    /// readable. The row says "title truncated", and the BODY, which is what a tester follows, keeps the step whole.
    /// </summary>
    private const int TitleBudget = ConditionEdit.MaxTitle - 3;

    /// <summary>Java's <c>\s</c>, which is ASCII-only: a Unicode-aware class would hash a no-break space differently from the stored keys.</summary>
    [GeneratedRegex(@"[ \t\n\x0B\f\r]+")]
    private static partial Regex Whitespace();

    /// <summary>
    /// The four bounds on <c>files</c>, all collected: a caller sending 300 files of 2 MiB each should be told both things. De-duplicated, so 300
    /// oversized files do not answer with 300 identical sentences.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ShapeErrors(IReadOnlyList<FeatureFileBody?> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var problems = new List<string>();
        if (files.Count == 0)
        {
            problems.Add("Send at least one .feature file.");
        }

        if (files.Count > MaxFiles)
        {
            problems.Add($"Send at most {MaxFiles} files in one request.");
        }

        var paths = new HashSet<string>(StringComparer.Ordinal);
        long total = 0;
        foreach (var file in files)
        {
            var path = file?.Path;
            if (string.IsNullOrWhiteSpace(path) || path.Length > MaxPath)
            {
                problems.Add($"Every file needs a path of 1 to {MaxPath} characters.");
                continue;
            }

            if (!paths.Add(path))
            {
                problems.Add($"Two files share the path '{path}'.");
            }

            var bytes = Encoding.UTF8.GetByteCount(file!.Content ?? string.Empty);
            if (bytes > MaxFileBytes)
            {
                problems.Add($"'{path}' is larger than 1 MiB.");
            }

            total += bytes;
        }

        if (total > MaxTotalBytes)
        {
            problems.Add("The files total more than 8 MiB.");
        }

        return problems.Count == 0
            ? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            : new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["files"] = [.. problems.Distinct(StringComparer.Ordinal)] };
    }

    /// <summary>One distinct Background step of a request: its library title (cut when over the budget) and its whole body.</summary>
    public sealed record BackgroundEntry(string Title, bool Truncated, IReadOnlyList<string> Body);

    public static BackgroundEntry EntryOf(BackgroundStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var truncated = step.Title.Length > ConditionEdit.MaxTitle;
        return new BackgroundEntry(truncated ? step.Title[..TitleBudget] + "…" : step.Title, truncated, step.Body);
    }

    /// <summary>
    /// <c>bg:</c> + the first 16 hex of SHA-256 over the normalised step: its lines joined with <c>\n</c>, each stripped, internal whitespace
    /// collapsed to one space. Two files that indent a Background differently (a formatting choice a linter makes for somebody) must hash the same,
    /// or a re-format of an automation repository would mint a second copy of every condition in it. 64 bits is plenty: a collision needs about four
    /// billion steps in one project.
    /// </summary>
    public static string KeyOf(BackgroundStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var normalised = string.Join('\n', step.Body.Select(line => Whitespace().Replace(line.Trim(), " ")));
        return KeyPrefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalised)).AsSpan(0, 8));
    }

    /// <summary>
    /// The distinct Background steps of a request, keyed by their hash — across the WHOLE request and not per file, which is the difference between
    /// a library and a pile. Insertion-ordered so the <c>conditions[]</c> section reads in the order the files were sent.
    /// </summary>
    public static IReadOnlyList<(string Key, BackgroundEntry Entry)> DistinctBackgrounds(IEnumerable<ParsedFeature> features)
    {
        ArgumentNullException.ThrowIfNull(features);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var distinct = new List<(string, BackgroundEntry)>();
        foreach (var step in features.SelectMany(feature => feature.Scenarios).SelectMany(scenario => scenario.Background))
        {
            var key = KeyOf(step);
            if (seen.Add(key))
            {
                distinct.Add((key, EntryOf(step)));
            }
        }

        return distinct;
    }

    /// <summary>
    /// The steps an update sends, with the ids of the stored rows it can keep. Each submitted step claims the first still-unclaimed stored row with
    /// the same <c>(keyword, action)</c>: a claimed row keeps its id and therefore every <c>step_result</c> recorded against it, an unclaimed stored
    /// row is deleted, and an unmatched submitted step is inserted. Claiming rather than matching on content alone binds a repeated step
    /// (<c>And I wait</c>) to the second row instead of the first one twice. Without it the reconcile deletes every row and re-inserts, which looks
    /// right on the case screen and loses the evidence of every run that ever executed the case.
    /// </summary>
    public static List<StepRequest> KeepStepIds(IReadOnlyList<(Guid Id, string? Keyword, string? Action)> stored, IReadOnlyList<GherkinStep> steps)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(steps);
        var available = stored.ToList();
        var kept = new List<StepRequest>(steps.Count);
        foreach (var step in steps)
        {
            Guid? id = null;
            var claimed = available.FindIndex(candidate => candidate.Keyword == step.Keyword && candidate.Action == step.Action);
            if (claimed >= 0)
            {
                id = available[claimed].Id;
                available.RemoveAt(claimed);
            }

            kept.Add(StepOf(step, id));
        }

        return kept;
    }

    public static StepRequest StepOf(GherkinStep step, Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        return new StepRequest(
            id,
            step.Keyword,
            step.Action,
            step.TestData,
            step.ExpectedResult,
            step.DocString,
            step.DataTable is { } table ? [.. table.Select(row => (IReadOnlyList<string?>?)[.. row])] : null);
    }

    /// <summary>
    /// The body an imported case is written from: everything the file states and nothing it does not. <c>priority</c> and <c>automationStatus</c> are
    /// the SPA's own New Case defaults except that <c>automationStatus</c> is <c>AUTOMATED</c>, the one thing the import knows (a scenario in a
    /// <c>.feature</c> file is run by a runner). Classification, postconditions and declines are never sent: null is "leave them alone", which is what
    /// makes a human's answer survive every re-import (api-surface §5.4, AM1).
    /// </summary>
    public static CaseRequest CaseRequestOf(
        ParsedScenario scenario,
        string automationKey,
        Guid? suiteId,
        Priority priority,
        IReadOnlyList<Guid> preconditions,
        IReadOnlyList<StepRequest> steps)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return new CaseRequest(
            scenario.Name,
            suiteId,
            null,
            scenario.Objective,
            null,
            StepFormat.GHERKIN,
            priority,
            null,
            AutomationStatus.AUTOMATED,
            automationKey,
            null,
            null,
            steps,
            ChangeComment,
            null,
            [.. scenario.Tags],
            null,
            null,
            [.. preconditions.Select(id => new ConditionRefBody(id, null))],
            null,
            null);
    }

    public static ImportTotals Totals(IEnumerable<ImportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var counts = rows.GroupBy(row => row.Action).ToDictionary(group => group.Key, group => group.Count());
        return new ImportTotals(
            counts.GetValueOrDefault(ImportRowAction.CREATE),
            counts.GetValueOrDefault(ImportRowAction.REFUSE),
            counts.GetValueOrDefault(ImportRowAction.SKIP),
            counts.GetValueOrDefault(ImportRowAction.UPDATE));
    }

    /// <summary>
    /// A write the plan expected to succeed and did not: reachable only when the plan and the service disagree, so what is left is a validation
    /// failure on content out of a file. Reported as a refused row naming the field, because the alternative is a 500 for one bad scenario in a folder
    /// of forty files.
    /// </summary>
    public static string WhyRefused(CaseWrite outcome) =>
        outcome is CaseWrite.Invalid invalid
            ? "refused: {" + string.Join(", ", invalid.Errors.Select(field => $"{field.Key}=[{string.Join(", ", field.Value)}]")) + "}"
            : "refused by the case write";
}
