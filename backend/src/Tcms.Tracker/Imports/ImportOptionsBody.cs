namespace Tcms.Tracker.Imports;

/// <summary>The two choices of the mapping step as sent; nullable, so that an unsent one is not read as <c>false</c>.</summary>
internal sealed record ImportOptionsBody(bool? LabelPerSprint = null, bool? PreserveBacklogOrder = null);
