namespace Tcms.Work;

/// <summary>
/// The contract's <c>CardAnnotationInput</c> as it is read: a calendar day is strictly <c>yyyy-MM-dd</c>. An absent member
/// is "leave it", which the endpoint tells from an explicit <c>null</c> by asking the body.
/// </summary>
internal sealed record AnnotationBody(string? Note, DateOnly? PersonalDueDate, bool? Flagged);
