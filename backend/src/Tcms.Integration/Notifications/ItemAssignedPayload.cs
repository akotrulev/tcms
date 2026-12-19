using System.Text.Json.Serialization;

namespace Tcms.Integration.Notifications;

/// <summary>This module's reading of <c>work.item_assigned</c>, which plan 030 produces.</summary>
internal sealed record ItemAssignedPayload(
    [property: JsonRequired] Guid EventId,
    Guid ItemId,
    string Title,
    [property: JsonRequired] Guid ProjectId,
    Guid AssigneeId);
