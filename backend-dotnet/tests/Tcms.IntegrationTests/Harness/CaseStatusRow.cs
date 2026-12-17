namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>case_status</c> row as a project adds one: <paramref name="Kind"/> is the stored <c>PASSED</c> … value.</summary>
public sealed record CaseStatusRow(string Name, string Kind, string Color, bool IsFinal, bool CountsAsPass, int Position);
