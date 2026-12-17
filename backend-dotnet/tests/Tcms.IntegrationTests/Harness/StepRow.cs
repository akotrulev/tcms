namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A <c>test_step</c> row: its position, the Gherkin keyword when it has one, the action and the optional columns.
/// <paramref name="DataTableJson"/> is a JSON array of rows; <c>ck_test_step_one_data</c> makes it and the doc string
/// alternatives.
/// </summary>
public sealed record StepRow(
    int Position,
    string? Keyword,
    string Action,
    string? TestData = null,
    string? ExpectedResult = null,
    string? DocString = null,
    string? DataTableJson = null);
