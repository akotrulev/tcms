namespace Tcms.IntegrationTests.Harness;

/// <summary>A PUBLISHED <c>doc_page</c> at version 1: its display key and the number behind it, its <c>ltree</c> path and title.</summary>
public sealed record PageRow(string Key, long KeySeq, string Path, string Title);
