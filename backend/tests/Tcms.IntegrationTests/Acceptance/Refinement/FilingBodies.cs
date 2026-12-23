using System.Globalization;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// <c>RefinementInput</c> member by member, so that a member a filing does not use is absent on the wire, and TD2's standard filings.
/// </summary>
public static class FilingBodies
{
    public const string Question = "What happens to a row whose invoice number already exists?";

    public const string Summary = "Criteria and three sub-tasks for the CSV import";

    /// <summary>TD2's F1 on <c>PAY-2</c>: four criteria (C1–C4), three sub-tasks (T1–T3) and one question.</summary>
    public static CaseBody Standard() =>
        Of(
            criteria:
            [
                "A file over 10 MB is refused",
                "A row with a bad date is reported with its line number",
                "The upload shows how many rows were imported",
                "Only a finance user can upload",
            ],
            issues:
            [
                Issue(
                    "Sub-task",
                    "Parse the CSV file",
                    stack: "Backend",
                    reference: "parse",
                    description: "Read the file row by row.",
                    criteria: ["A quoted comma stays inside its field"]),
                Issue("Sub-task", "Store imported invoices", stack: "Backend", reference: "store"),
                Issue("Sub-task", "Build the upload screen", stack: "Frontend", reference: "screen", needs: ["store"]),
            ],
            questions: [Question],
            summary: Summary);

    public static CaseBody Of(
        IReadOnlyList<string>? criteria = null,
        IReadOnlyList<CaseBody>? issues = null,
        IReadOnlyList<string>? questions = null,
        string? summary = null)
    {
        var body = new CaseBody();
        if (summary is not null)
        {
            body.With("summary", summary);
        }

        if (questions is not null)
        {
            body.With("questions", questions);
        }

        if (criteria is not null)
        {
            body.With("criteria", criteria);
        }

        if (issues is not null)
        {
            body.With("issues", issues);
        }

        return body;
    }

    public static CaseBody Criteria(params string[] criteria) => Of(criteria: criteria);

    public static CaseBody Issue(
        string typeName,
        string title,
        string? stack = null,
        string? reference = null,
        string? description = null,
        IReadOnlyList<string>? criteria = null,
        IReadOnlyList<string>? needs = null)
    {
        var body = new CaseBody();
        if (reference is not null)
        {
            body.With("ref", reference);
        }

        body.With("typeName", typeName).With("title", title);
        if (description is not null)
        {
            body.With("description", description);
        }

        if (stack is not null)
        {
            body.With("stackName", stack);
        }

        if (criteria is not null)
        {
            body.With("criteria", criteria);
        }

        if (needs is not null)
        {
            body.With("needs", needs);
        }

        return body;
    }

    /// <summary><paramref name="count"/> texts <c>"{prefix} 01"</c> onwards.</summary>
    public static string[] Numbered(string prefix, int count) =>
        Enumerable.Range(1, count)
            .Select(number => string.Create(CultureInfo.InvariantCulture, $"{prefix} {number:D2}"))
            .ToArray();

    /// <summary>
    /// TD2's W-4 rows 1–4, filed on <c>PAY-2</c>. <c>P03 Ghost</c> names a stack the project never had, beside <c>P03</c>'s archived one.
    /// </summary>
    public static CaseBody[] StoryRows() =>
    [
        Issue("Sub-task", "P01"),
        Issue("Sub-task", "P02", stack: "Backend"),
        Issue("Sub-task", "P03", stack: "Mobile"),
        Issue("Sub-task", "P03 Ghost", stack: "Ghost"),
        Issue("Task", "P04 Task"),
        Issue("Story", "P04 Story"),
        Issue("Epic", "P04 Epic"),
        Issue("Chore", "P04 Chore"),
    ];

    /// <summary>TD2's W-4 rows 5–11, filed on <c>PAY-1</c>.</summary>
    public static CaseBody[] EpicRows() =>
    [
        Issue("Story", "P05"),
        Issue("Story", "P06", stack: "Backend"),
        Issue("Task", "P07"),
        Issue("Task", "P08", stack: "Backend"),
        Issue("Bug", "P09"),
        Issue("Spike", "P10", stack: "Backend"),
        Issue("Sub-task", "P11 Sub-task"),
        Issue("Epic", "P11 Epic"),
    ];

    /// <summary>TD2's W-5: one existing and 16 new criteria, 13 <c>Backend</c> sub-tasks and 11 questions.</summary>
    public static CaseBody OverEveryLimit() =>
        Of(
            criteria: ["A row with no amount is reported", .. Numbered("Rule", 16)],
            issues: Numbered("Step", 13).Select(title => Issue("Sub-task", title, stack: "Backend")).ToArray(),
            questions: Numbered("Q", 11).Select(question => question.Replace(" ", string.Empty, StringComparison.Ordinal)).ToArray());

    public static string Text(int length) => new('x', length);
}
