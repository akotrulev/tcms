using System.Text.Json.Serialization;
using Tcms.Project;

namespace Tcms.Integration.Notifications;

/// <summary>This module's reading of <c>review.requested</c>. Exactly one of the two assignee members is set.</summary>
internal sealed record ReviewRequestedPayload(
    [property: JsonRequired] Guid EventId,
    Guid ReviewId,
    [property: JsonRequired] Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    Guid? AssigneeUserId,
    Guid? AssigneeTeamId,
    Guid? RequestedBy);
