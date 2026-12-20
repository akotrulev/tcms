namespace Tcms.IntegrationTests.Harness;

/// <summary>The issue columns of one <c>EXTERNAL_ISSUE</c> row of <c>case_doc_link</c>, the mirror a case's links are read from.</summary>
public sealed record MirroredIssue(string? Provider, string? Host, string? IssueId, bool Stale);
