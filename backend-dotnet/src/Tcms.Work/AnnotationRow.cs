namespace Tcms.Work;

/// <summary>What the annotation upsert returns: the stored row after the merge.</summary>
internal sealed record AnnotationRow(string? Note, DateOnly? PersonalDueDate, bool Flagged);
