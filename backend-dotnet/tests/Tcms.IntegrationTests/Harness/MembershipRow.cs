namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>company_membership</c> row's status and the company's name for the person.</summary>
public sealed record MembershipRow(MembershipState State, string DisplayName, DateTimeOffset? AcceptedAt);
