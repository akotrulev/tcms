namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>audit_event</c> with its targets and changes as text, whatever its action is called (plan 035 Q1).</summary>
public sealed record AuditLine(Guid Id, Guid? ActorUserId, Guid? ProjectId, string Targets, string Changes);
