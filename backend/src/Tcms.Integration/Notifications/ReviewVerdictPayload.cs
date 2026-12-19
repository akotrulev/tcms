using System.Text.Json.Serialization;
using Tcms.Project;

namespace Tcms.Integration.Notifications;

/// <summary>
/// This module's reading of <c>review.endorsed</c> and <c>review.changes_requested</c>. There is no verdict member: the event
/// name is the verdict.
/// </summary>
internal sealed record ReviewVerdictPayload(
    [property: JsonRequired] Guid EventId,
    Guid ReviewId,
    [property: JsonRequired] Guid ProjectId,
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    Guid ReviewerId,
    Guid? SubmittedBy,
    string? Comment);
