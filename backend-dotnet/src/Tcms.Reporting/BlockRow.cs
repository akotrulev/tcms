namespace Tcms.Reporting;

/// <summary>One block of a documentation page, as a coverage report reads it. <paramref name="Level"/> is a heading's, when it has a readable one.</summary>
internal sealed record BlockRow(Guid Id, int Position, string BlockType, string Text, int? Level);
