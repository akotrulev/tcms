namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An <c>audit_event</c> row as stored: who (and through which token, when one acted), what, where, and the top-level entries of its <c>changes</c> JSON, each
/// value as JSON text reads it (<c>PROJECT</c>, <c>false</c>), empty when there are none.
/// </summary>
public sealed record AuditRow(
    Guid? ActorUserId, IReadOnlyList<Guid> TargetIds, Guid? ProjectId, IReadOnlyDictionary<string, string> Changes, Guid? ActorTokenId);
