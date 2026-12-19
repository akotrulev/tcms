using System.Text.Json.Serialization;
using Tcms.Project;

namespace Tcms.Integration.Notifications;

/// <summary>This module's reading of <c>review.approved</c>.</summary>
internal sealed record ReviewApprovedPayload(
    [property: JsonRequired] Guid EventId,
    Guid ReviewId,
    [property: JsonRequired] Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    int SubjectVersionNo,
    Guid? ApprovedBy,
    Guid? SubmittedBy);
