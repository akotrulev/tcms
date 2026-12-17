namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>team_membership</c> row as stored: who, whether they lead the team, and since when.</summary>
public sealed record TeamMembershipRow(Guid UserId, bool IsLead, DateTimeOffset JoinedAt);
