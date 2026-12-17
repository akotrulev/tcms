namespace Tcms.Project;

/// <summary>Who to ask: exactly one of a person and a team — <see cref="ReviewAssigneeEdit"/> refuses both and neither.</summary>
internal sealed record ReviewAssignmentBody(Guid? UserId, Guid? TeamId);
