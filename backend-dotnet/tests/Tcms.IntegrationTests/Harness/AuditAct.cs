namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One act to seed into <see cref="CompanyId"/>'s trail: no <see cref="ProjectId"/> is a company-scope act, no
/// <see cref="ActorUserId"/> an unattended job, and an <see cref="ActorTokenId"/> beside the person a token-driven one.
/// </summary>
public sealed record AuditAct(
    Guid CompanyId, Guid? ProjectId, Guid? ActorUserId, string Action, DateTimeOffset OccurredAt, Guid? ActorTokenId = null);
