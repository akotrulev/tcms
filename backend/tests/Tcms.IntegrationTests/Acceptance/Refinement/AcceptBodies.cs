using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>The request bodies, member by member, with the test cases' literals (<c>F1</c>, <c>FE</c>, <c>W-5</c>).</summary>
public static class AcceptBodies
{
    public const string C1 = "A file over 10 MB is refused";
    public const string C2 = "A row with a bad date is reported with its line number";
    public const string C3 = "The upload shows how many rows were imported";
    public const string C4 = "Only a finance user can upload";
    public const string T1 = "Parse the CSV file";
    public const string T2 = "Store imported invoices";
    public const string T3 = "Build the upload screen";

    public const string EpicCriterion = "Every supplier invoice can be traced to its import file";
    public const string EpicStory = "Approve imported invoices";
    public const string EpicTask = "Document the CSV format";
    public const string EpicBug = "Fix the currency rounding";

    /// <summary>The standard filing on <c>PAY-2</c>.</summary>
    public static CaseBody F1() =>
        new CaseBody()
            .With("summary", "Criteria and three sub-tasks for the CSV import")
            .With("questions", new[] { "What happens to a row whose invoice number already exists?" })
            .With("criteria", new[] { C1, C2, C3, C4 })
            .With(
                "issues",
                new[]
                {
                    Issue("Sub-task", T1, "Backend", "parse")
                        .With("description", "Read the file row by row.")
                        .With("criteria", new[] { "A quoted comma stays inside its field" }),
                    Issue("Sub-task", T2, "Backend", "store"),
                    Issue("Sub-task", T3, "Frontend", "screen", "store"),
                });

    /// <summary>The standard filing on the epic <c>PAY-1</c>.</summary>
    public static CaseBody EpicFiling() =>
        new CaseBody()
            .With("criteria", new[] { EpicCriterion })
            .With(
                "issues",
                new[]
                {
                    Issue("Story", EpicStory),
                    Issue("Task", EpicTask, "Backend"),
                    Issue("Bug", EpicBug, "Backend"),
                });

    /// <summary>15 criteria and 12 <c>Backend</c> sub-tasks: the most one round holds.</summary>
    public static CaseBody FullRound() =>
        new CaseBody()
            .With("criteria", Enumerable.Range(1, 15).Select(number => $"Rule {number:00}").ToArray())
            .With("issues", Enumerable.Range(1, 12).Select(number => Issue("Sub-task", $"Step {number:00}", "Backend")).ToArray());

    public static CaseBody Criteria(params string[] texts) => new CaseBody().With("criteria", texts);

    public static CaseBody Issues(params CaseBody[] issues) => new CaseBody().With("issues", issues);

    /// <summary>A proposed issue; a stack and a ref only when named, needs only when given.</summary>
    public static CaseBody Issue(string typeName, string title, string? stackName = null, string? itemRef = null, params string[] needs)
    {
        var issue = new CaseBody().With("typeName", typeName).With("title", title);
        if (stackName is not null)
        {
            issue.With("stackName", stackName);
        }

        if (itemRef is not null)
        {
            issue.With("ref", itemRef);
        }

        return needs.Length > 0 ? issue.With("needs", needs) : issue;
    }

    /// <summary>An item accepted as proposed: <c>itemId</c> and nothing else; <c>With</c> adds an edit.</summary>
    public static CaseBody Item(Guid itemId) => new CaseBody().With("itemId", itemId);

    public static CaseBody Accept(params CaseBody[] items) => new CaseBody().With("items", items);

    public static CaseBody Accept(params Guid[] itemIds) => Accept(itemIds.Select(Item).ToArray());
}
