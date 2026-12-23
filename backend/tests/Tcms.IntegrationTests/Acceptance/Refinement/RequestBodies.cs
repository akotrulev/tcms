using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary><c>RefinementRequestInput</c>, and TD2's standard filing F1, member by member.</summary>
public static class RequestBodies
{
    public const string Question = "What happens to a row whose invoice number already exists?";

    public const string Summary = "Criteria and three sub-tasks for the CSV import";

    public const string BigFile = "A file over 10 MB is refused";

    public const string FinanceOnly = "Only a finance user can upload";

    public static IReadOnlyList<string> StandardTitles { get; } =
    [
        BigFile,
        "A row with a bad date is reported with its line number",
        "The upload shows how many rows were imported",
        FinanceOnly,
        "Parse the CSV file",
        "Store imported invoices",
        "Build the upload screen",
    ];

    /// <summary>A request; a null <paramref name="note"/> is left out of the body.</summary>
    public static CaseBody Ask(string? note = null) => note is null ? new CaseBody() : new CaseBody().With("note", note);

    /// <summary>F1: four criteria, two <c>Backend</c> sub-tasks, a <c>Frontend</c> one that needs the second, and a question.</summary>
    public static CaseBody Standard() =>
        new CaseBody()
            .With("summary", Summary)
            .With("questions", new[] { Question })
            .With("criteria", StandardTitles.Take(4).ToArray())
            .With(
                "issues",
                new[]
                {
                    SubTask("parse", "Parse the CSV file", "Backend")
                        .With("description", "Read the file row by row.")
                        .With("criteria", new[] { "A quoted comma stays inside its field" }),
                    SubTask("store", "Store imported invoices", "Backend"),
                    SubTask("screen", "Build the upload screen", "Frontend").With("needs", new[] { "store" }),
                });

    public static CaseBody Criterion(string text) => new CaseBody().With("criteria", new[] { text });

    private static CaseBody SubTask(string reference, string title, string stack) =>
        new CaseBody().With("ref", reference).With("typeName", "Sub-task").With("title", title).With("stackName", stack);
}
