namespace Tcms.Tracker.Issues;

/// <summary>One row of the checklist as the editor sends it back: no id, because the list is written whole.</summary>
internal sealed record CriterionBody(string? Text, bool Done);
