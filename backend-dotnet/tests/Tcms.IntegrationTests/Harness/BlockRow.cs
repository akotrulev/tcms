namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>doc_block</c> row: its place on the page, its type, its text and, for headings and list items, its level.</summary>
public sealed record BlockRow(int Position, string Type, string Text, int? Level = null);
